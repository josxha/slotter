using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Resources;

namespace Slotter.Authorization;

/// <summary>
/// User manager that makes the first account an administrator, keeps at least one administrator,
/// and records account creation and deletion in the event log.
/// All account creation paths (registration, external login, LDAP) go through <see cref="CreateAsync(ApplicationUser)"/>.
/// </summary>
/// <remarks>
/// Both checks run in one transaction. Microsoft.Data.Sqlite starts transactions with BEGIN IMMEDIATE, which takes
/// the write lock, so concurrent creations or deletions are serialized and see each other's result.
/// </remarks>
public sealed class SlotterUserManager(
    IUserStore<ApplicationUser> store,
    IOptions<IdentityOptions> optionsAccessor,
    IPasswordHasher<ApplicationUser> passwordHasher,
    IEnumerable<IUserValidator<ApplicationUser>> userValidators,
    IEnumerable<IPasswordValidator<ApplicationUser>> passwordValidators,
    ILookupNormalizer keyNormalizer,
    IdentityErrorDescriber errors,
    IServiceProvider services,
    ILogger<UserManager<ApplicationUser>> logger,
    ApplicationDbContext db,
    IStringLocalizer<AppStrings> localizer,
    IEventRecorder events,
    TimeProvider time)
    : UserManager<ApplicationUser>(store, optionsAccessor, passwordHasher, userValidators, passwordValidators, keyNormalizer, errors, services, logger)
{
    public override Task<IdentityResult> CreateAsync(ApplicationUser user) => CreateAsync(user, null);

    /// <summary>
    /// Creates the account and links the external login in one transaction, so a failed link leaves no account behind.
    /// </summary>
    public Task<IdentityResult> CreateWithLoginAsync(ApplicationUser user, UserLoginInfo login) =>
        CreateAsync(user, () => AddLoginAsync(user, login));

    private async Task<IdentityResult> CreateAsync(ApplicationUser user, Func<Task<IdentityResult>>? thenAsync)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            // The caller owns the transaction. Not recorded: the recorder's own connection would wait on its write lock.
            // Such a caller must record AccountCreated after its commit; the warning makes a missing event visible.
            var created = await CreateAndPromoteAsync(user, thenAsync);
            if (created.Succeeded)
            {
                Logger.LogWarning("Account {UserName} was created inside a caller transaction; event {Type} is not recorded here.",
                    user.UserName, EventTypes.Authentication.AccountCreated);
            }

            return created;
        }

        IdentityResult result;
        await using (var tx = await db.Database.BeginTransactionAsync(CancellationToken))
        {
            result = await CreateAndPromoteAsync(user, thenAsync);
            if (!result.Succeeded)
            {
                if (thenAsync is not null)
                {
                    // The account may already be inserted; undo it together with the failed second step.
                    await tx.RollbackAsync(CancellationToken);
                    db.ChangeTracker.Clear();
                }

                return result;
            }

            await tx.CommitAsync(CancellationToken);
        }

        await RecordAsync(EventTypes.Authentication.AccountCreated, user);
        return result;
    }

    private async Task<IdentityResult> CreateAndPromoteAsync(ApplicationUser user, Func<Task<IdentityResult>>? thenAsync)
    {
        user.CreatedAt = time.GetUtcNow().UtcDateTime;
        var result = await base.CreateAsync(user);
        if (result.Succeeded && thenAsync is not null)
        {
            result = await thenAsync();
        }

        if (!result.Succeeded || await db.Users.CountAsync(CancellationToken) != 1)
        {
            return result;
        }

        var added = await AddToRoleAsync(user, Roles.Administrator);
        if (added.Succeeded)
        {
            Logger.LogInformation("First account {UserName} got role {Role}.", user.UserName, Roles.Administrator);
        }
        else
        {
            Logger.LogError("Adding role {Role} to first account {UserName} failed: {Errors}", Roles.Administrator, user.UserName,
                string.Join("; ", added.Errors.Select(e => e.Description)));
        }

        return result;
    }

    /// <summary>
    /// Rejects deleting the last active member of <see cref="Roles.Administrator"/>. Inside a caller-owned transaction the check runs
    /// in that transaction and nothing is recorded; the caller rolls back on failure and records <c>AccountDeleted</c> after commit.
    /// </summary>
    public override async Task<IdentityResult> DeleteAsync(ApplicationUser user)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            var wasAdministrator = await IsInRoleAsync(user, Roles.Administrator);
            var deleted = await base.DeleteAsync(user);
            return deleted.Succeeded && wasAdministrator && !await db.AnyActiveAdministratorAsync(CancellationToken) ? LastAdministratorError() : deleted;
        }

        if (!await IsInRoleAsync(user, Roles.Administrator))
        {
            var deleted = await base.DeleteAsync(user);
            if (deleted.Succeeded)
            {
                await RecordAsync(EventTypes.Authentication.AccountDeleted, user, EventSubject.DeletedUser(user));
            }

            return deleted;
        }

        await using var tx = await db.Database.BeginTransactionAsync(CancellationToken);
        var result = await base.DeleteAsync(user);
        if (!result.Succeeded)
        {
            return result;
        }

        if (!await db.AnyActiveAdministratorAsync(CancellationToken))
        {
            await tx.RollbackAsync(CancellationToken);
            db.ChangeTracker.Clear();
            return LastAdministratorError();
        }

        await tx.CommitAsync(CancellationToken);
        await RecordAsync(EventTypes.Authentication.AccountDeleted, user, EventSubject.DeletedUser(user));
        return result;
    }

    private IdentityResult LastAdministratorError() => IdentityResult.Failed(new IdentityError
    {
        Code = RoleIssueCodes.LastAdministrator,
        Description = localizer[$"Role_Err_{RoleIssueCodes.LastAdministrator}"],
    });

    private Task RecordAsync(string type, ApplicationUser user, EventSubject? subject = null) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Authentication, type, Subject: subject ?? EventSubject.User(user),
            Details: new Dictionary<string, string> { [EventDetailKeys.Method] = user.LoginMethod.ToString() }));
}
