using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Npgsql;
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
/// Both checks run in one transaction, which takes
/// the write lock (<see cref="Slotter.Data.WriteLock"/>), so concurrent creations or deletions are serialized and see each other's result.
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
        var result = await SaveUniqueAsync(user, () => base.CreateAsync(user));
        if (result.Succeeded && thenAsync is not null)
        {
            result = await thenAsync();
        }

        if (!result.Succeeded || await db.Users.CountAsync(CancellationToken) != 1)
        {
            return result;
        }

        // AddToRoleAsync takes a name; the built-in name is fixed (BuiltInRoles).
        var added = await AddToRoleAsync(user, BuiltInRoles.Administrator.Name);
        if (added.Succeeded)
        {
            Logger.LogInformation("First account {UserName} got role {Role}.", user.UserName, BuiltInRoles.Administrator.Name);
        }
        else
        {
            Logger.LogError("Adding role {Role} to first account {UserName} failed: {Errors}", BuiltInRoles.Administrator.Name, user.UserName,
                string.Join("; ", added.Errors.Select(e => e.Description)));
        }

        return result;
    }

    protected override Task<IdentityResult> UpdateUserAsync(ApplicationUser user) => SaveUniqueAsync(user, () => base.UpdateUserAsync(user));

    /// <summary>
    /// Turns a unique violation on user name or email into the Identity error the validators give. Validators check before the save
    /// but outside its transaction, so a concurrent save of the same value reaches the unique index instead.
    /// </summary>
    private async Task<IdentityResult> SaveUniqueAsync(ApplicationUser user, Func<Task<IdentityResult>> save)
    {
        try
        {
            return await save();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique
                                          && unique.ConstraintName is UserNameIndex or EmailIndex)
        {
            Logger.LogWarning("Saving account {UserName} hit the unique index {Index}.", user.UserName, unique.ConstraintName);
            // The failed entity stays tracked; later saves on this context would retry it.
            db.Entry(user).State = EntityState.Detached;
            return IdentityResult.Failed(unique.ConstraintName == EmailIndex
                ? ErrorDescriber.DuplicateEmail(user.Email ?? "")
                : ErrorDescriber.DuplicateUserName(user.UserName ?? ""));
        }
    }

    private Task<bool> IsAdministratorAsync(ApplicationUser user) =>
        db.UserRoles.AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == BuiltInRoles.AdministratorId, CancellationToken);

    private const string UserNameIndex = "UserNameIndex";
    private const string EmailIndex = "EmailIndex";

    /// <summary>
    /// Rejects deleting the last active member of <see cref="BuiltInRoles.Administrator"/>. Inside a caller-owned transaction the check runs
    /// in that transaction and nothing is recorded; the caller rolls back on failure and records <c>AccountDeleted</c> after commit.
    /// </summary>
    public override async Task<IdentityResult> DeleteAsync(ApplicationUser user)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            var wasAdministrator = await IsAdministratorAsync(user);
            var deleted = await base.DeleteAsync(user);
            return deleted.Succeeded && wasAdministrator && !await db.AnyActiveAdministratorAsync(CancellationToken) ? LastAdministratorError() : deleted;
        }

        if (!await IsAdministratorAsync(user))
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
