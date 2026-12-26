using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Slotter.Authentication;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;

namespace Slotter.Users;

public enum UserStatusFilter
{
    All,
    Active,
    Deactivated,
}

public sealed record UserSummary(
    string Id,
    string UserName,
    string? FullName,
    string? Email,
    LoginMethod LoginMethod,
    bool IsDeactivated,
    IReadOnlyList<string> Roles,
    DateTime? LastActivityAt = null);

/// <summary>Column the user list is sorted by. Ties are broken by user name.</summary>
public enum UserSortField
{
    UserName,
    Name,
    Email,
    LastActivity,
}

/// <param name="Descending">Reverse order. Accounts without the value (e.g. never active) always come last.</param>
public sealed record UserSort(UserSortField Field = UserSortField.UserName, bool Descending = false);

public sealed record UserPage(IReadOnlyList<UserSummary> Items, int Total);

/// <summary>
/// Editable account fields. <see cref="RoleIds"/> null = leave roles unchanged; <see cref="Attributes"/> null = leave attributes
/// unchanged, otherwise the given keys are set (empty removes) and other keys stay. On update, required is checked only for the given keys.
/// </summary>
public sealed class UserInput
{
    /// <summary>Copy for editing, so the loaded state stays unchanged until saved.</summary>
    public UserInput Clone()
    {
        var copy = (UserInput)MemberwiseClone();
        copy.Attributes = Attributes is null ? null : new Dictionary<string, string?>(Attributes);
        return copy;
    }

    public string UserName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public Dictionary<string, string?>? Attributes { get; set; }
    public IReadOnlyCollection<string>? RoleIds { get; set; }
}

/// <summary>An account as shown in the user form, with what the acting user may do with it.</summary>
public sealed record UserDetails(
    string Id,
    UserInput Input,
    LoginMethod LoginMethod,
    bool IsDeactivated,
    bool HasPassword,
    IReadOnlyList<string> RoleIds,
    bool IsSelf,
    bool CanManageAccount);

/// <summary>A problem with an operation. <see cref="Field"/> names the input field it belongs to, if any.</summary>
public sealed record UserIssue(string Code, string? Field = null, string? Message = null);

/// <summary>Outcome of a change. <see cref="EmailSent"/> is null when no email was requested.</summary>
public sealed record UserResult(IReadOnlyList<UserIssue> Issues, string? Id = null, bool? EmailSent = null)
{
    public bool Succeeded => Issues.Count == 0;

    public static UserResult Ok(string? id = null, bool? emailSent = null) => new([], id, emailSent);

    public static UserResult Fail(string code, string? field = null, string? message = null) => new([new UserIssue(code, field, message)]);
}

public static class UserIssueCodes
{
    public const string NotPermitted = "NotPermitted";
    public const string NotFound = "NotFound";
    public const string UserNameRequired = "UserNameRequired";
    public const string UserNameInUse = "UserNameInUse";
    public const string EmailRequired = "EmailRequired";
    public const string EmailInvalid = "EmailInvalid";
    public const string EmailInUse = "EmailInUse";
    public const string PasswordRequired = "PasswordRequired";
    public const string ExternalProfile = "ExternalProfile";
    public const string OwnAccount = "OwnAccount";
    public const string MissingPermissions = "MissingPermissions";
    public const string RolesNotPermitted = "RolesNotPermitted";

    /// <summary>A role with implicit members (<see cref="BuiltInRoles.SignedInUsers"/>) cannot be assigned.</summary>
    public const string ImplicitRole = "ImplicitRole";
    public const string LastAdministrator = "LastAdministrator";
    public const string DeletionFailed = "DeletionFailed";
    public const string AttributeRequired = "AttributeRequired";
    public const string AttributeTooLong = "AttributeTooLong";
    public const string AttributeUnknown = "AttributeUnknown";
    public const string AttributeSourced = "AttributeSourced";
    public const string AttributeReadOnly = "AttributeReadOnly";

    /// <summary>Password accounts and password actions while <c>Accounts:AllowLocalSignIn</c> is false.</summary>
    public const string LocalSignInDisabled = "LocalSignInDisabled";

    /// <summary>Identity error; the localized text is in <see cref="UserIssue.Message"/>.</summary>
    public const string Identity = "Identity";
}

/// <summary>Input field names used in <see cref="UserIssue.Field"/>.</summary>
public static class UserFields
{
    public const string UserName = nameof(UserInput.UserName);
    public const string Email = nameof(UserInput.Email);
    public const string Password = "Password";

    /// <summary>Field name of a custom attribute, also used in the <c>Fields</c> event detail.</summary>
    public static string Attribute(string key) => "attr:" + key;
}

/// <summary>
/// Called inside the deletion transaction before an account is deleted, so features can delete or keep data the user owns.
/// Throwing aborts the deletion.
/// </summary>
public interface IUserDeletionParticipant
{
    Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct);
}

/// <summary>
/// Manages accounts for users with <see cref="Permissions.ManageUsers"/>. Profiles of all accounts can be changed; password
/// actions, deactivation and deletion need all permissions of the target account (<see cref="RoleRules.CanPassOn"/>).
/// Each operation runs in its own DI scope, so Identity works on a fresh context also inside interactive components.
/// </summary>
public sealed class UserAdminService(
    IServiceScopeFactory scopeFactory,
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissionStore,
    RoleService roleService,
    UserAttributeCatalog attributes,
    IEventRecorder events,
    ILogger<UserAdminService> logger,
    SignInModes modes)
{
    public const int PageSize = 50;
    public const int MaxLength = 256;

    /// <summary>Password accounts can sign in (<c>Accounts:AllowLocalSignIn</c>); otherwise they cannot be created and get no password actions.</summary>
    public bool LocalSignInAllowed => modes.LocalSignInAllowed;

    /// <summary>Accounts sorted by user name, filtered by search term (see <see cref="UserSearch"/>, plus attribute values) and status.</summary>
    public Task<UserPage> ListAsync(ClaimsPrincipal actor, string? term, UserStatusFilter status, int page, CancellationToken ct = default) =>
        ListAsync(actor, term, status, page, new UserSort(), ct);

    /// <summary>As <see cref="ListAsync(ClaimsPrincipal, string?, UserStatusFilter, int, CancellationToken)"/>, sorted by <paramref name="sort"/>.</summary>
    public async Task<UserPage> ListAsync(ClaimsPrincipal actor, string? term, UserStatusFilter status, int page, UserSort sort,
        CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return new UserPage([], 0);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = db.Users.AsNoTracking();
        if (UserSearch.NormalizeTerm(term) is { } normalized)
        {
            // Also match values of defined attributes, e.g. a student number.
            var keys = attributes.Definitions.Select(d => d.Key).ToList();
            var byProfile = db.Users.Matching(normalized).Select(u => u.Id);
            var byAttribute = db.UserAttributeValues.Where(v => keys.Contains(v.Key) && v.Value.ToLower().Contains(normalized)).Select(v => v.UserId);
            query = query.Where(u => byProfile.Contains(u.Id) || byAttribute.Contains(u.Id));
        }

        query = status switch
        {
            UserStatusFilter.Active => query.Where(u => !u.IsDeactivated),
            UserStatusFilter.Deactivated => query.Where(u => u.IsDeactivated),
            _ => query,
        };

        var total = await query.CountAsync(ct);
        var users = await Sorted(query, sort)
            .Skip(Math.Max(page, 0) * PageSize)
            .Take(PageSize)
            .Select(u => new
            {
                u.Id, u.UserName, u.FirstName, u.LastName, u.Email, u.LoginMethod, u.IsDeactivated, u.LastActivityAt,
                Roles = db.UserRoles.Where(ur => ur.UserId == u.Id).Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name).ToList(),
            })
            .ToListAsync(ct);

        return new UserPage(users.Select(u => new UserSummary(u.Id, u.UserName ?? "", UserSearch.FullName(u.FirstName, u.LastName), u.Email,
                u.LoginMethod, u.IsDeactivated, u.Roles.Where(r => r is not null).Select(r => r!).Order(StringComparer.CurrentCultureIgnoreCase).ToList(),
                u.LastActivityAt))
            .ToList(), total);
    }

    /// <summary>ICU collation of PostgreSQL: culture-aware order (case and accents secondary) independent of the database locale.</summary>
    private const string SortCollation = "und-x-icu";

    private static IOrderedQueryable<ApplicationUser> Sorted(IQueryable<ApplicationUser> query, UserSort sort)
    {
        var d = sort.Descending;
        var ordered = sort.Field switch
        {
            // Sorted by the shown name ("first last"); accounts without a value come last in both directions.
            UserSortField.Name => OrderText(query.OrderBy(u => u.FirstName == null && u.LastName == null),
                u => EF.Functions.Collate(((u.FirstName ?? "") + " " + (u.LastName ?? "")).Trim(), SortCollation), d),
            UserSortField.Email => OrderText(query.OrderBy(u => u.Email == null), u => EF.Functions.Collate(u.Email!, SortCollation), d),
            UserSortField.LastActivity => d
                ? query.OrderBy(u => u.LastActivityAt == null).ThenByDescending(u => u.LastActivityAt)
                : query.OrderBy(u => u.LastActivityAt == null).ThenBy(u => u.LastActivityAt),
            _ => d
                ? query.OrderByDescending(u => EF.Functions.Collate(u.UserName!, SortCollation))
                : query.OrderBy(u => EF.Functions.Collate(u.UserName!, SortCollation)),
        };
        return ordered.ThenBy(u => EF.Functions.Collate(u.UserName!, SortCollation));
    }

    private static IOrderedQueryable<ApplicationUser> OrderText(IOrderedQueryable<ApplicationUser> query,
        System.Linq.Expressions.Expression<Func<ApplicationUser, string>> key, bool descending) =>
        descending ? query.ThenByDescending(key) : query.ThenBy(key);

    public async Task<UserDetails?> GetAsync(ClaimsPrincipal actor, string id, CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null)
        {
            return null;
        }

        var roleIds = await db.UserRoles.Where(ur => ur.UserId == id).Select(ur => ur.RoleId).ToListAsync(ct);
        var input = new UserInput
        {
            UserName = user.UserName ?? "",
            Email = user.Email ?? "",
            FirstName = user.FirstName,
            LastName = user.LastName,
            Attributes = (await UserAttributeStore.GetAsync(db, attributes, user.Id, ct)).ToDictionary(a => a.Key, string? (a) => a.Value),
            RoleIds = roleIds,
        };
        return new UserDetails(user.Id, input, user.LoginMethod, user.IsDeactivated, user.PasswordHash is not null, roleIds,
            IsSelf(actor, user.Id), await CanManageAccountAsync(actor, user.Id, ct));
    }

    /// <summary>
    /// Creates a local account. With <paramref name="password"/> no email is sent; without it the account has no password and
    /// the user receives an invitation with a link to set one.
    /// </summary>
    public async Task<UserResult> CreateAsync(ClaimsPrincipal actor, UserInput input, string? password, CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return UserResult.Fail(UserIssueCodes.NotPermitted);
        }

        if (!LocalSignInAllowed)
        {
            return UserResult.Fail(UserIssueCodes.LocalSignInDisabled);
        }

        Normalize(input);
        var invite = string.IsNullOrEmpty(password);
        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var issues = await ValidateAsync(users, input, null);
        var attributeValues = input.Attributes ?? [];
        issues.AddRange(ValidateAttributes(LoginMethod.Password, attributeValues, partial: false));
        var roleIds = input.RoleIds ?? [];
        if (await CheckRoleChangesAsync(actor, roleIds, [], ct) is { } roleIssue)
        {
            issues.Add(roleIssue);
        }

        if (issues.Count > 0)
        {
            return new UserResult(issues);
        }

        var user = new ApplicationUser { LoginMethod = LoginMethod.Password, EmailConfirmed = true };
        Apply(input, user);

        // Inside a caller transaction SlotterUserManager does not record AccountCreated; it is recorded below with the invitation result.
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var created = invite ? await users.CreateAsync(user) : await users.CreateAsync(user, password!);
            if (!created.Succeeded)
            {
                return new UserResult(Map(created.Errors));
            }

            await UserAttributeStore.ApplyAsync(db, user.Id, attributeValues, ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var roleErrors = await ApplyRolesAsync(actor, user.Id, roleIds, [], ct);

        bool? sent = null;
        if (invite)
        {
            sent = await SendInvitationAsync(scope.ServiceProvider, users, user, ct);
        }

        await RecordAsync(actor, EventTypes.Authentication.AccountCreated, user, new()
        {
            [EventDetailKeys.Method] = user.LoginMethod.ToString(),
            [EventDetailKeys.Invitation] = sent switch
            {
                null => InvitationStates.None,
                true => InvitationStates.Sent,
                false => InvitationStates.Failed,
            },
        });
        return new UserResult(roleErrors, user.Id, sent);
    }

    /// <summary>Changes profile fields and, if <see cref="UserInput.RoleIds"/> is set, roles.</summary>
    public async Task<UserResult> UpdateAsync(ClaimsPrincipal actor, string id, UserInput input, CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return UserResult.Fail(UserIssueCodes.NotPermitted);
        }

        Normalize(input);
        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByIdAsync(id);
        if (user is null)
        {
            return UserResult.Fail(UserIssueCodes.NotFound);
        }

        var changed = ChangedFields(input, user);
        if (changed.Count > 0 && user.HasExternalProfile)
        {
            return UserResult.Fail(UserIssueCodes.ExternalProfile);
        }

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // User name and email are sign-in and recovery identifiers: changing them on a more privileged account would allow a takeover.
        var identifiersChanged = changed.Contains(nameof(UserInput.UserName)) || changed.Contains(nameof(UserInput.Email));
        if (identifiersChanged && !await CanManageAccountAsync(actor, user.Id, ct))
        {
            return UserResult.Fail(UserIssueCodes.MissingPermissions);
        }

        var currentRoles = await db.UserRoles.Where(ur => ur.UserId == id).Select(ur => ur.RoleId).ToListAsync(ct);
        var targetRoles = input.RoleIds ?? currentRoles;

        var issues = changed.Count > 0 ? await ValidateAsync(users, input, user.Id) : [];
        if (input.Attributes is not null)
        {
            issues.AddRange(ValidateAttributes(user.LoginMethod, input.Attributes, partial: true));
        }

        if (await CheckRoleChangesAsync(actor, targetRoles, currentRoles, ct) is { } roleIssue)
        {
            issues.Add(roleIssue);
        }

        if (issues.Count > 0)
        {
            return new UserResult(issues);
        }

        // Attribute changes are tracked by the same context, so the user update below saves them too.
        var changedAttributes = input.Attributes is null ? [] : await UserAttributeStore.ApplyAsync(db, user.Id, input.Attributes, ct);
        changed.AddRange(changedAttributes.Select(UserFields.Attribute));
        if (changedAttributes.Count > 0 && changed.Count == changedAttributes.Count)
        {
            await db.SaveChangesAsync(ct);
        }

        if (changed.Count > changedAttributes.Count)
        {
            Apply(input, user);
            user.EmailConfirmed = true;

            // A new stamp invalidates reset tokens sent to the old address. The own session stays valid until the next check.
            var updated = identifiersChanged && !IsSelf(actor, user.Id)
                ? await users.UpdateSecurityStampAsync(user)
                : await users.UpdateAsync(user);
            if (!updated.Succeeded)
            {
                return new UserResult(Map(updated.Errors));
            }
        }

        if (changed.Count > 0)
        {
            await RecordAsync(actor, EventTypes.Authentication.AccountChanged, user,
                new() { [EventDetailKeys.Fields] = string.Join(", ", changed) });
        }

        return new UserResult(await ApplyRolesAsync(actor, user.Id, targetRoles, currentRoles, ct), user.Id);
    }

    /// <summary>Replaces the password of a local account. The password is not sent anywhere.</summary>
    public async Task<UserResult> SetPasswordAsync(ClaimsPrincipal actor, string id, string password, CancellationToken ct = default)
    {
        if (!LocalSignInAllowed)
        {
            return UserResult.Fail(UserIssueCodes.LocalSignInDisabled);
        }

        if (string.IsNullOrEmpty(password))
        {
            return UserResult.Fail(UserIssueCodes.PasswordRequired, UserFields.Password);
        }

        return await WithManagedAccountAsync(actor, id, requireLocal: true, ct, async (scope, users, user) =>
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var result = await users.ResetPasswordAsync(user, token, password);
            if (!result.Succeeded)
            {
                return new UserResult(Map(result.Errors));
            }

            await RecordAsync(actor, EventTypes.Authentication.PasswordSetByAdmin, user, []);
            return UserResult.Ok(user.Id);
        });
    }

    /// <summary>Sends the invitation email with a link to set a password. The current password stays valid.</summary>
    public Task<UserResult> SendSetPasswordEmailAsync(ClaimsPrincipal actor, string id, CancellationToken ct = default)
    {
        if (!LocalSignInAllowed)
        {
            return Task.FromResult(UserResult.Fail(UserIssueCodes.LocalSignInDisabled));
        }

        return WithManagedAccountAsync(actor, id, requireLocal: true, ct, async (scope, users, user) =>
        {
            var sent = await SendInvitationAsync(scope, users, user, ct);
            if (sent)
            {
                await RecordAsync(actor, EventTypes.Authentication.SetPasswordEmailSent, user, []);
            }

            return UserResult.Ok(user.Id, sent);
        });
    }

    /// <summary>Deactivates or reactivates an account. Deactivation ends sessions at the next security stamp check.</summary>
    public Task<UserResult> SetDeactivatedAsync(ClaimsPrincipal actor, string id, bool deactivated, CancellationToken ct = default) =>
        WithManagedAccountAsync(actor, id, requireLocal: false, ct, async (scope, users, user) =>
        {
            if (user.IsDeactivated == deactivated)
            {
                return UserResult.Ok(user.Id);
            }

            if (deactivated && IsSelf(actor, user.Id))
            {
                return UserResult.Fail(UserIssueCodes.OwnAccount);
            }

            var db = scope.GetRequiredService<ApplicationDbContext>();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            user.IsDeactivated = deactivated;
            var result = await users.UpdateSecurityStampAsync(user);
            if (!result.Succeeded)
            {
                return new UserResult(Map(result.Errors));
            }

            if (deactivated && !await db.AnyActiveAdministratorAsync(ct))
            {
                return UserResult.Fail(UserIssueCodes.LastAdministrator);
            }

            await tx.CommitAsync(ct);
            await RecordAsync(actor, deactivated ? EventTypes.Authentication.AccountDeactivated : EventTypes.Authentication.AccountReactivated,
                user, []);
            return UserResult.Ok(user.Id);
        });

    /// <summary>
    /// Deletes an account permanently. Every <see cref="IUserDeletionParticipant"/> runs first, in the same transaction,
    /// with <paramref name="deleteOwnedData"/>.
    /// </summary>
    public Task<UserResult> DeleteAsync(ClaimsPrincipal actor, string id, bool deleteOwnedData, CancellationToken ct = default) =>
        WithManagedAccountAsync(actor, id, requireLocal: false, ct, async (scope, users, user) =>
        {
            if (IsSelf(actor, user.Id))
            {
                return UserResult.Fail(UserIssueCodes.OwnAccount);
            }

            var db = scope.GetRequiredService<ApplicationDbContext>();
            await using (var tx = await db.Database.BeginTransactionAsync(ct))
            {
                if (await DeleteInTransactionAsync(scope, users, user, deleteOwnedData, ct) is { } failed)
                {
                    return failed;
                }

                await tx.CommitAsync(ct);
            }

            await RecordDeletedAsync(EventActor.From(actor), user, deleteOwnedData, ct);
            return UserResult.Ok();
        });

    /// <summary>
    /// Deletes the signed-in user's own account (self-service, after the page checked the password). Kept data is anonymized like
    /// deletion by an administrator without "delete owned data".
    /// </summary>
    public async Task<UserResult> DeleteOwnAccountAsync(string userId, CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByIdAsync(userId) is not { } user)
        {
            return UserResult.Fail(UserIssueCodes.NotFound);
        }

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            if (await DeleteInTransactionAsync(scope.ServiceProvider, users, user, deleteOwnedData: false, ct) is { } failed)
            {
                return failed;
            }

            await tx.CommitAsync(ct);
        }

        await RecordDeletedAsync(null, user, deleteOwnedData: false, ct);
        return UserResult.Ok();
    }

    /// <summary>
    /// Runs every <see cref="IUserDeletionParticipant"/> and deletes the account inside the open transaction of the scope's
    /// <see cref="ApplicationDbContext"/>. Returns null on success; on failure the caller rolls back. Checks no permissions.
    /// </summary>
    internal async Task<UserResult?> DeleteInTransactionAsync(IServiceProvider scope, UserManager<ApplicationUser> users, ApplicationUser user,
        bool deleteOwnedData, CancellationToken ct)
    {
        var db = scope.GetRequiredService<ApplicationDbContext>();
        try
        {
            foreach (var participant in scope.GetServices<IUserDeletionParticipant>())
            {
                await participant.OnDeletingAsync(db, user, deleteOwnedData, ct);
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Deletion of account {UserName} aborted by a deletion participant.", user.UserName);
            return UserResult.Fail(UserIssueCodes.DeletionFailed);
        }

        var result = await users.DeleteAsync(user);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code == RoleIssueCodes.LastAdministrator)
                ? UserResult.Fail(UserIssueCodes.LastAdministrator)
                : new UserResult(Map(result.Errors));
        }

        return null;
    }

    /// <summary>Records "account deleted" after commit, without the account's name (see <see cref="EventLogDeletionParticipant"/>).</summary>
    internal Task RecordDeletedAsync(EventActor? actor, ApplicationUser user, bool deleteOwnedData, CancellationToken ct) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Authentication, EventTypes.Authentication.AccountDeleted, actor,
            EventSubject.DeletedUser(user), new Dictionary<string, string>
            {
                [EventDetailKeys.Method] = user.LoginMethod.ToString(),
                [EventDetailKeys.OwnedData] = deleteOwnedData ? OwnedDataStates.Deleted : OwnedDataStates.Kept,
            }), ct);

    /// <summary>True if the acting user holds every permission of the account, so account actions grant nothing new.
    /// Accounts of administrators are only managed by administrators, like membership in <see cref="BuiltInRoles.Administrator"/>.</summary>
    public async Task<bool> CanManageAccountAsync(ClaimsPrincipal actor, string userId, CancellationToken ct = default)
    {
        if (await permissionStore.IsAdministratorAsync(userId, ct))
        {
            return ActorId(actor) is { } actorId && await permissionStore.IsAdministratorAsync(actorId, ct);
        }

        return RoleRules.CanPassOn(await roleService.ActorPermissionsAsync(actor, ct), await permissionStore.GetPermissionsAsync(userId, ct));
    }

    /// <summary>True if the acting user may assign roles in the user form.</summary>
    public async Task<bool> CanAssignRolesAsync(ClaimsPrincipal actor, CancellationToken ct = default) =>
        ActorId(actor) is { } actorId && await permissionStore.HasPermissionAsync(actorId, Permissions.ManageRoleMembers, ct);

    private async Task<UserResult> WithManagedAccountAsync(ClaimsPrincipal actor, string id, bool requireLocal, CancellationToken ct,
        Func<IServiceProvider, UserManager<ApplicationUser>, ApplicationUser, Task<UserResult>> action)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return UserResult.Fail(UserIssueCodes.NotPermitted);
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByIdAsync(id);
        if (user is null)
        {
            return UserResult.Fail(UserIssueCodes.NotFound);
        }

        if (requireLocal && user.HasExternalProfile)
        {
            return UserResult.Fail(UserIssueCodes.ExternalProfile);
        }

        if (!await CanManageAccountAsync(actor, user.Id, ct))
        {
            return UserResult.Fail(UserIssueCodes.MissingPermissions);
        }

        return await action(scope.ServiceProvider, users, user);
    }

    private async Task<bool> SendInvitationAsync(IServiceProvider services, UserManager<ApplicationUser> users, ApplicationUser user, CancellationToken ct)
    {
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var link = "account/reset-password?code=" + WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        if (!await users.HasPasswordAsync(user))
        {
            // First password: the page asks for the legal documents (legal-documents).
            link += "&invitation=true";
        }

        return await services.GetRequiredService<IAccountEmailSender>().SendInvitationAsync(user, user.Email!, link, ct);
    }

    /// <summary>Rejects role changes without <see cref="Permissions.ManageRoleMembers"/> or on roles the actor cannot pass on.</summary>
    private async Task<UserIssue?> CheckRoleChangesAsync(ClaimsPrincipal actor, IReadOnlyCollection<string> target, IReadOnlyCollection<string> current,
        CancellationToken ct)
    {
        var changed = target.Except(current).Concat(current.Except(target)).ToList();
        if (changed.Count == 0)
        {
            return null;
        }

        if (!await CanAssignRolesAsync(actor, ct))
        {
            return new UserIssue(UserIssueCodes.RolesNotPermitted);
        }

        if (changed.Any(BuiltInRoles.HasImplicitMembers))
        {
            return new UserIssue(UserIssueCodes.ImplicitRole);
        }

        var issues = await roleService.MemberChangeIssuesAsync(actor, changed, ct);
        return changed.Select(id => issues[id]).FirstOrDefault(i => i is not null) switch
        {
            null => null,
            RoleIssueCodes.MissingPermissions => new UserIssue(UserIssueCodes.MissingPermissions),
            var issue => new UserIssue(UserIssueCodes.Identity, Message: $"Role_Err_{issue}"),
        };
    }

    private async Task<List<UserIssue>> ApplyRolesAsync(ClaimsPrincipal actor, string userId, IReadOnlyCollection<string> target,
        IReadOnlyCollection<string> current, CancellationToken ct)
    {
        var issues = new List<UserIssue>();
        foreach (var roleId in target.Except(current))
        {
            var result = await roleService.AddMemberAsync(actor, roleId, userId, ct);
            issues.AddRange(result.Errors.Select(e => new UserIssue(UserIssueCodes.Identity, Message: $"Role_Err_{e}")));
        }

        foreach (var roleId in current.Except(target))
        {
            var result = await roleService.RemoveMemberAsync(actor, roleId, userId, ct);
            issues.AddRange(result.Errors.Select(e => new UserIssue(UserIssueCodes.Identity, Message: $"Role_Err_{e}")));
        }

        return issues;
    }

    private static async Task<List<UserIssue>> ValidateAsync(UserManager<ApplicationUser> users, UserInput input, string? id)
    {
        var issues = new List<UserIssue>();
        if (input.UserName.Length == 0)
        {
            issues.Add(new UserIssue(UserIssueCodes.UserNameRequired, UserFields.UserName));
        }
        else if (await users.FindByNameAsync(input.UserName) is { } byName && byName.Id != id)
        {
            issues.Add(new UserIssue(UserIssueCodes.UserNameInUse, UserFields.UserName));
        }

        if (input.Email.Length == 0)
        {
            issues.Add(new UserIssue(UserIssueCodes.EmailRequired, UserFields.Email));
        }
        else if (input.Email.Length > MaxLength || !new EmailAddressAttribute().IsValid(input.Email))
        {
            issues.Add(new UserIssue(UserIssueCodes.EmailInvalid, UserFields.Email));
        }
        else if (await UniqueEmailValidator.IsEmailTakenAsync(users, input.Email, id))
        {
            issues.Add(new UserIssue(UserIssueCodes.EmailInUse, UserFields.Email));
        }

        return issues;
    }


    private static List<UserIssue> Map(IEnumerable<IdentityError> errors) =>
        errors.Select(e => e.Code switch
        {
            nameof(IdentityErrorDescriber.DuplicateUserName) => new UserIssue(UserIssueCodes.UserNameInUse, UserFields.UserName),
            nameof(IdentityErrorDescriber.InvalidUserName) => new UserIssue(UserIssueCodes.Identity, UserFields.UserName, e.Description),
            nameof(IdentityErrorDescriber.DuplicateEmail) => new UserIssue(UserIssueCodes.EmailInUse, UserFields.Email),
            nameof(IdentityErrorDescriber.InvalidEmail) => new UserIssue(UserIssueCodes.EmailInvalid, UserFields.Email),
            _ when e.Code.StartsWith("Password", StringComparison.Ordinal) => new UserIssue(UserIssueCodes.Identity, UserFields.Password, e.Description),
            _ => new UserIssue(UserIssueCodes.Identity, null, e.Description),
        }).ToList();

    private static void Normalize(UserInput input)
    {
        input.UserName = (input.UserName ?? "").Trim();
        input.Email = (input.Email ?? "").Trim();
        input.FirstName = Clean(input.FirstName);
        input.LastName = Clean(input.LastName);
    }

    private static string? Clean(string? value) => UserAttributeRules.Clean(value);

    /// <summary>Sourced attributes are read-only; required applies to attributes that are not sourced (see <see cref="UserAttributeStore.Validate"/>).</summary>
    private List<UserIssue> ValidateAttributes(LoginMethod method, IReadOnlyDictionary<string, string?> values, bool partial)
    {
        var issues = values.Keys.Where(k => attributes.IsSourced(method, k))
            .Select(k => new UserIssue(UserIssueCodes.AttributeSourced, UserFields.Attribute(k)))
            .ToList();
        var editable = values.Where(v => !attributes.IsSourced(method, v.Key)).ToDictionary();
        var required = attributes.Definitions.Where(d => d.Required && !attributes.IsSourced(method, d.Key)).Select(d => d.Key);
        issues.AddRange(UserAttributeStore.Validate(attributes, editable, required, partial));
        return issues;
    }

    private static void Apply(UserInput input, ApplicationUser user)
    {
        user.UserName = input.UserName;
        user.Email = input.Email;
        user.FirstName = input.FirstName;
        user.LastName = input.LastName;
    }

    private static List<string> ChangedFields(UserInput input, ApplicationUser user)
    {
        var changed = new List<string>();
        void Check(string field, string? newValue, string? oldValue)
        {
            if (!string.Equals(newValue ?? "", oldValue ?? "", StringComparison.Ordinal))
            {
                changed.Add(field);
            }
        }

        Check(nameof(UserInput.UserName), input.UserName, user.UserName);
        Check(nameof(UserInput.Email), input.Email, user.Email);
        Check(nameof(UserInput.FirstName), input.FirstName, user.FirstName);
        Check(nameof(UserInput.LastName), input.LastName, user.LastName);
        return changed;
    }

    private async Task<bool> IsPermittedAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        ActorId(actor) is { } userId && await permissionStore.HasPermissionAsync(userId, Permissions.ManageUsers, ct);

    private static string? ActorId(ClaimsPrincipal actor) => actor.FindFirstValue(ClaimTypes.NameIdentifier);

    private static bool IsSelf(ClaimsPrincipal actor, string userId) => ActorId(actor) == userId;

    private Task RecordAsync(ClaimsPrincipal actor, string type, ApplicationUser user, Dictionary<string, string> details) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Authentication, type, EventActor.From(actor),
            EventSubject.User(user), details));
}

/// <summary>Values of <see cref="EventDetailKeys.Invitation"/>.</summary>
public static class InvitationStates
{
    public const string None = "None";
    public const string Sent = "Sent";
    public const string Failed = "Failed";
}

/// <summary>Values of <see cref="EventDetailKeys.OwnedData"/>.</summary>
public static class OwnedDataStates
{
    public const string Deleted = "Deleted";
    public const string Kept = "Kept";
}
