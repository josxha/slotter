using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Authentication;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.ViewAs;

/// <summary>Why a view cannot be started or continued.</summary>
public static class ViewIssues
{
    public const string NotPermitted = "NotPermitted";
    public const string AlreadyInView = "AlreadyInView";
    public const string NoRole = "NoRole";
    public const string RoleNotFound = "RoleNotFound";
    public const string ImplicitRole = "ImplicitRole";
    public const string AdministratorsOnly = "AdministratorsOnly";
    public const string MissingPermissions = "MissingPermissions";
    public const string NotMember = "NotMember";
    public const string UserNotFound = "UserNotFound";
    public const string Deactivated = "Deactivated";
    public const string OwnAccount = "OwnAccount";
    public const string ViewerInvalid = "ViewerInvalid";
}

/// <summary>Why a view ended; codes with resx key <c>EventValue_{Code}</c>.</summary>
public static class ViewEndReasons
{
    public const string Ended = "ViewEndedByViewer";
    public const string SignedOut = "ViewSignedOut";
    public const string NoLongerAllowed = "ViewNoLongerAllowed";
}

/// <summary>A role that can be selected for a view.</summary>
public sealed record ViewRoleChoice(string Id, string Name);

/// <summary>Result of starting a view: the principal of the view, or the issue.</summary>
public sealed record ViewStart(ClaimsPrincipal? Principal, string? Issue);

/// <summary>
/// Starts, checks and ends views as roles or as a user (view-as). A view never exceeds the viewer's own permissions: the viewer must
/// hold every permission of each selected role or of the viewed user, and only administrators view as administrators.
/// The principals are signed in by the endpoints (<see cref="ViewEndpoints"/>).
/// </summary>
public sealed class ViewService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    UserManager<ApplicationUser> userManager,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
    SignInModes modes,
    IEventRecorder events)
{
    /// <summary>Whether <paramref name="actor"/> may start a view as roles now.</summary>
    public Task<bool> MayViewAsRolesAsync(ClaimsPrincipal actor, CancellationToken ct = default) => MayStartAsync(actor, Permissions.ViewAsRoles, ct);

    /// <summary>Whether <paramref name="actor"/> may start a view as a user now.</summary>
    public Task<bool> MayViewAsUsersAsync(ClaimsPrincipal actor, CancellationToken ct = default) => MayStartAsync(actor, Permissions.ViewAsUsers, ct);

    /// <summary>Roles <paramref name="actor"/> may view as, built-in roles first, then by name; empty without permission.</summary>
    public async Task<List<ViewRoleChoice>> RoleChoicesAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        if (!await MayViewAsRolesAsync(actor, ct))
        {
            return [];
        }

        var actorId = actor.UserId();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roles = await db.Roles.AsNoTracking().Where(r => r.Id != BuiltInRoles.SignedInUsersId).Select(r => new { r.Id, r.Name }).ToListAsync(ct);
        var ids = roles.Select(r => r.Id).ToList();
        var rolePermissions = await RolePermissionsAsync(db, ids, ct);
        var own = await permissions.GetOwnPermissionsAsync(actorId, ct);
        var admin = await permissions.IsOwnAdministratorAsync(actorId, ct);
        var member = (await db.UserRoles.Where(ur => ur.UserId == actorId).Select(ur => ur.RoleId).ToListAsync(ct)).ToHashSet();
        var grants = admin || own.Contains(Permissions.ManageRoleMembers);
        // As in MembershipIssueAsync: RoleIssue covers the permissions, so a role is offered to members and to those who may grant it.
        return roles
            .Where(r => RoleIssue(r.Id, rolePermissions, own, admin) is null && (grants || member.Contains(r.Id)))
            .Select(r => new ViewRoleChoice(r.Id, r.Name ?? r.Id))
            .OrderBy(r => !BuiltInRoles.IsBuiltIn(r.Id))
            .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Active accounts matching <paramref name="term"/> that <paramref name="actor"/> may view as; empty without permission.</summary>
    public async Task<List<BookingPerson>> SearchUsersAsync(ClaimsPrincipal actor, string? term, CancellationToken ct = default)
    {
        if (UserSearch.NormalizeTerm(term) is not { } normalized || !await MayViewAsUsersAsync(actor, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var found = await UserSearch.ActivePeopleAsync(db, normalized, ct);
        var result = new List<BookingPerson>();
        foreach (var person in found)
        {
            if (await UserIssueAsync(actor.UserId(), person.Id, ct) is null)
            {
                result.Add(person);
            }
        }

        return result;
    }

    /// <summary>Why <paramref name="actor"/> may not view as user <paramref name="userId"/>, or null if they may.</summary>
    public async Task<string?> UserViewIssueAsync(ClaimsPrincipal actor, string userId, CancellationToken ct = default) =>
        ViewClaims.Read(actor) is not null ? ViewIssues.AlreadyInView
        : !await MayViewAsUsersAsync(actor, ct) ? ViewIssues.NotPermitted
        : await UserIssueAsync(actor.UserId(), userId, ct);

    /// <summary>Starts a view as <paramref name="roleIds"/> for <paramref name="actor"/>.</summary>
    public async Task<ViewStart> StartAsRolesAsync(ClaimsPrincipal actor, IReadOnlyCollection<string> roleIds, bool persistent,
        CancellationToken ct = default)
    {
        var ids = roleIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        if (ViewClaims.Read(actor) is not null)
        {
            return new ViewStart(null, ViewIssues.AlreadyInView);
        }

        if (!await MayViewAsRolesAsync(actor, ct))
        {
            return new ViewStart(null, ViewIssues.NotPermitted);
        }

        if (await RolesIssueAsync(actor.UserId(), ids, ct) is { } issue)
        {
            return new ViewStart(null, issue);
        }

        var viewer = await userManager.FindByIdAsync(actor.UserId());
        if (viewer is null)
        {
            return new ViewStart(null, ViewIssues.ViewerInvalid);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var names = await db.Roles.AsNoTracking().Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.Name ?? r.Id, ct);
        var roles = ids.Select(id => (id, names[id])).OrderBy(r => r.Item2, StringComparer.CurrentCultureIgnoreCase).ToList();
        var principal = await claimsFactory.CreateAsync(viewer);
        ViewClaims.Add((ClaimsIdentity)principal.Identity!, viewer.Id, await StampAsync(viewer), persistent, roles);
        await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Authentication, EventTypes.Authentication.ViewAsRolesStarted,
            EventActor.From(viewer), null, new Dictionary<string, string> { [EventDetailKeys.Roles] = string.Join(", ", roles.Select(r => r.Item2)) }), ct);
        return new ViewStart(principal, null);
    }

    /// <summary>Starts a view as user <paramref name="userId"/> for <paramref name="actor"/>.</summary>
    public async Task<ViewStart> StartAsUserAsync(ClaimsPrincipal actor, string userId, bool persistent, CancellationToken ct = default)
    {
        if (await UserViewIssueAsync(actor, userId, ct) is { } issue)
        {
            return new ViewStart(null, issue);
        }

        var viewer = await userManager.FindByIdAsync(actor.UserId());
        var viewed = await userManager.FindByIdAsync(userId);
        if (viewer is null || viewed is null)
        {
            return new ViewStart(null, viewer is null ? ViewIssues.ViewerInvalid : ViewIssues.UserNotFound);
        }

        var principal = await claimsFactory.CreateAsync(viewed);
        ViewClaims.Add((ClaimsIdentity)principal.Identity!, viewer.Id, await StampAsync(viewer), persistent, []);
        await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Authentication, EventTypes.Authentication.ViewAsUserStarted,
            EventActor.From(viewer), EventSubject.User(viewed)), ct);
        return new ViewStart(principal, null);
    }

    /// <summary>
    /// Why the view of <paramref name="principal"/> may not continue, or null if it may or no view is active: the viewer must still be an active,
    /// unchanged account with the view permission, and the view must still be allowed (see <see cref="UserViewIssueAsync"/>).
    /// </summary>
    public async Task<string?> ValidateAsync(ClaimsPrincipal principal, CancellationToken ct = default)
    {
        if (ViewClaims.Read(principal) is not { } view)
        {
            return null;
        }

        var viewer = await userManager.FindByIdAsync(view.ViewerId);
        if (viewer is null || !await IsValidViewerAsync(viewer, view.ViewerStamp))
        {
            return ViewIssues.ViewerInvalid;
        }

        var permission = view.IsUserView ? Permissions.ViewAsUsers : Permissions.ViewAsRoles;
        if (!await permissions.HasOwnPermissionAsync(viewer.Id, permission, ct))
        {
            return ViewIssues.NotPermitted;
        }

        return view.IsUserView
            ? await UserIssueAsync(viewer.Id, view.ViewedUserId!, ct)
            : await RolesIssueAsync(viewer.Id, view.RoleIds, ct);
    }

    /// <summary>
    /// Ends the view of <paramref name="principal"/> and records why. Returns the viewer's own principal, or null if the viewer may no
    /// longer be signed in (deleted, deactivated, changed security stamp); then the caller signs out.
    /// </summary>
    public async Task<ClaimsPrincipal?> EndAsync(ClaimsPrincipal principal, string reason, CancellationToken ct = default)
    {
        if (ViewClaims.Read(principal) is not { } view)
        {
            return principal;
        }

        var viewer = await userManager.FindByIdAsync(view.ViewerId);
        var details = new Dictionary<string, string> { [EventDetailKeys.Reason] = reason };
        if (!view.IsUserView)
        {
            details[EventDetailKeys.Roles] = string.Join(", ", view.RoleNames);
        }

        EventSubject? subject = null;
        if (view.IsUserView)
        {
            var viewed = await userManager.FindByIdAsync(view.ViewedUserId!);
            subject = viewed is null ? new EventSubject(SubjectTypes.User, view.ViewedUserId!, null) : EventSubject.User(viewed);
        }

        await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Authentication, EventTypes.Authentication.ViewEnded,
            viewer is null ? new EventActor(view.ViewerId, view.ViewerId) : EventActor.From(viewer), subject, details), ct);
        return viewer is not null && await IsValidViewerAsync(viewer, view.ViewerStamp) ? await claimsFactory.CreateAsync(viewer) : null;
    }

    private async Task<bool> MayStartAsync(ClaimsPrincipal actor, string permission, CancellationToken ct) =>
        ViewClaims.Read(actor) is null && actor.UserId() is { Length: > 0 } id && await permissions.HasOwnPermissionAsync(id, permission, ct);

    private async Task<bool> IsValidViewerAsync(ApplicationUser viewer, string? stamp) =>
        !viewer.IsDeactivated
        && !(viewer.LoginMethod == LoginMethod.Password && !modes.LocalSignInAllowed)
        && (!userManager.SupportsUserSecurityStamp || await userManager.GetSecurityStampAsync(viewer) == stamp);

    private async Task<string?> StampAsync(ApplicationUser user) =>
        userManager.SupportsUserSecurityStamp ? await userManager.GetSecurityStampAsync(user) : null;

    private async Task<string?> UserIssueAsync(string viewerId, string userId, CancellationToken ct)
    {
        if (userId == viewerId)
        {
            return ViewIssues.OwnAccount;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var viewed = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => new { u.IsDeactivated }).SingleOrDefaultAsync(ct);
        if (viewed is null)
        {
            return ViewIssues.UserNotFound;
        }

        if (viewed.IsDeactivated)
        {
            return ViewIssues.Deactivated;
        }

        if (await permissions.IsOwnAdministratorAsync(userId, ct))
        {
            return await permissions.IsOwnAdministratorAsync(viewerId, ct) ? null : ViewIssues.AdministratorsOnly;
        }

        var own = await permissions.GetOwnPermissionsAsync(viewerId, ct);
        if (!RoleRules.CanPassOn(own, await permissions.GetOwnPermissionsAsync(userId, ct)))
        {
            return ViewIssues.MissingPermissions;
        }

        // Roles also grant access without permissions (resources, option values, events, announcements).
        var roleIds = await db.UserRoles.Where(ur => ur.UserId == userId).Select(ur => ur.RoleId).ToListAsync(ct);
        return await MembershipIssueAsync(db, viewerId, own, false, roleIds, ct);
    }

    /// <summary>
    /// A view holds roles only if the viewer could hold them: as a member, or with "Manage role members" and every permission of the
    /// role, the rule for adding members. Administrators may view as every role.
    /// </summary>
    private async Task<string?> MembershipIssueAsync(ApplicationDbContext db, string viewerId, IReadOnlySet<string> own, bool admin,
        IReadOnlyCollection<string> roleIds, CancellationToken ct)
    {
        if (admin || roleIds.Count == 0)
        {
            return null;
        }

        var member = await db.UserRoles.Where(ur => ur.UserId == viewerId && roleIds.Contains(ur.RoleId)).Select(ur => ur.RoleId).ToListAsync(ct);
        if (member.Count == roleIds.Count)
        {
            return null;
        }

        if (!own.Contains(Permissions.ManageRoleMembers))
        {
            return ViewIssues.NotMember;
        }

        var others = roleIds.Except(member).ToList();
        var rolePermissions = await RolePermissionsAsync(db, others, ct);
        return others.All(id => RoleRules.CanPassOn(own, RoleRules.FilterPermissions(rolePermissions[id]))) ? null : ViewIssues.NotMember;
    }

    private async Task<string?> RolesIssueAsync(string viewerId, IReadOnlyCollection<string> roleIds, CancellationToken ct)
    {
        if (roleIds.Count == 0)
        {
            return ViewIssues.NoRole;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.Roles.CountAsync(r => roleIds.Contains(r.Id), ct) < roleIds.Count)
        {
            return ViewIssues.RoleNotFound;
        }

        var rolePermissions = await RolePermissionsAsync(db, roleIds, ct);
        var own = await permissions.GetOwnPermissionsAsync(viewerId, ct);
        var admin = await permissions.IsOwnAdministratorAsync(viewerId, ct);
        return roleIds.Select(id => RoleIssue(id, rolePermissions, own, admin)).FirstOrDefault(issue => issue is not null)
               ?? await MembershipIssueAsync(db, viewerId, own, admin, roleIds, ct);
    }

    private static string? RoleIssue(string roleId, ILookup<string, string> rolePermissions, IReadOnlySet<string> own, bool admin) =>
        BuiltInRoles.HasImplicitMembers(roleId) ? ViewIssues.ImplicitRole
        : BuiltInRoles.HoldsAllPermissions(roleId) ? (admin ? null : ViewIssues.AdministratorsOnly)
        : RoleRules.CanPassOn(own, RoleRules.FilterPermissions(rolePermissions[roleId])) ? null
        : ViewIssues.MissingPermissions;

    private static async Task<ILookup<string, string>> RolePermissionsAsync(ApplicationDbContext db, IReadOnlyCollection<string> roleIds,
        CancellationToken ct) =>
        (await db.RoleClaims.Where(c => roleIds.Contains(c.RoleId) && c.ClaimType == Permissions.ClaimType)
            .Select(c => new { c.RoleId, c.ClaimValue }).ToListAsync(ct))
        .ToLookup(c => c.RoleId, c => c.ClaimValue ?? "");
}
