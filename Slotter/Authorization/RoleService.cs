using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Authorization;

/// <summary>A role in the list. <see cref="MemberCount"/> is 0 for a role with <see cref="ImplicitMembers"/>.</summary>
public sealed record RoleSummary(string Id, string Name, bool IsBuiltIn, int MemberCount, IReadOnlyList<string> Permissions,
    bool HoldsAllPermissions = false, bool ImplicitMembers = false);

public sealed record RoleMember(string UserId, string UserName, string? FullName, string? Email);

public sealed record RoleDetails(string Id, string Name, bool IsBuiltIn, IReadOnlyList<string> Permissions,
    bool HoldsAllPermissions = false, bool ImplicitMembers = false);

/// <summary>One page of the members of a role and the number of all matching members.</summary>
public sealed record RoleMemberPage(IReadOnlyList<RoleMember> Items, int Total);

/// <summary>
/// Outcome of a change. <see cref="Errors"/> holds <see cref="RoleIssueCodes"/>; empty = success.
/// <see cref="Detail"/> holds names for the message, e.g. the resources for <see cref="RoleIssueCodes.RoleUsedByResource"/>.
/// </summary>
public sealed record RoleResult(IReadOnlyList<string> Errors, string? Id = null, string? Detail = null)
{
    public bool Succeeded => Errors.Count == 0;

    public static RoleResult Ok(string? id = null) => new([], id);

    public static RoleResult Fail(string code, string? detail = null) => new([code], Detail: detail);
}

/// <summary>
/// Manages roles, their permissions and members; changes are recorded in the event log. Reading requires
/// <see cref="Permissions.ManageRoles"/> or <see cref="Permissions.ManageRoleMembers"/>, creating, changing and deleting roles
/// <see cref="Permissions.ManageRoles"/>, changing members <see cref="Permissions.ManageRoleMembers"/>. A role can only be created,
/// changed, deleted or have its members changed by a user who holds all of its permissions (<see cref="RoleRules.CanPassOn"/>); for
/// <see cref="BuiltInRoles.Administrator"/> that means administrators only. Built-in roles are handled by their flags (<see cref="BuiltInRole"/>).
/// </summary>
public sealed class RoleService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissionStore,
    ILookupNormalizer normalizer,
    IEventRecorder events,
    LocalClock clock)
{
    public const int SearchMinLength = UserSearch.MinLength;
    public const int SearchMaxResults = UserSearch.MaxResults;

    /// <summary>Members per page on the role form.</summary>
    public const int MemberPageSize = 25;

    /// <summary>All roles, built-in roles first (<see cref="BuiltInRoles.All"/>), then by name.</summary>
    public async Task<List<RoleSummary>> GetAllAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        if (!await MayReadAsync(actor, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roles = await db.Roles.AsNoTracking()
            .Select(r => new
            {
                r.Id,
                r.Name,
                Members = db.UserRoles.Count(ur => ur.RoleId == r.Id),
                Permissions = db.RoleClaims.Where(c => c.RoleId == r.Id && c.ClaimType == Permissions.ClaimType).Select(c => c.ClaimValue).ToList(),
            })
            .ToListAsync(ct);

        return roles
            .Select(r => new RoleSummary(r.Id, r.Name ?? "", BuiltInRoles.IsBuiltIn(r.Id), r.Members,
                BuiltInRoles.HoldsAllPermissions(r.Id) ? Permissions.All : RoleRules.FilterPermissions(r.Permissions),
                BuiltInRoles.HoldsAllPermissions(r.Id), BuiltInRoles.HasImplicitMembers(r.Id)))
            .OrderBy(r => BuiltInRoles.ListOrder(r.Id))
            .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>One role with permissions and members (sorted by user name), or null.</summary>
    public async Task<RoleDetails?> GetAsync(ClaimsPrincipal actor, string id, CancellationToken ct = default)
    {
        if (!await MayReadAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (role is null)
        {
            return null;
        }

        return new RoleDetails(role.Id, role.Name ?? "", BuiltInRoles.IsBuiltIn(id), await RolePermissionsAsync(db, role, ct),
            BuiltInRoles.HoldsAllPermissions(id), BuiltInRoles.HasImplicitMembers(id));
    }

    /// <summary>
    /// Page <paramref name="page"/> (from 0) of the members of role <paramref name="roleId"/>, by user name, <see cref="MemberPageSize"/> per page;
    /// filtered by <paramref name="term"/> like <see cref="UserSearch"/> (ignored if shorter than <see cref="SearchMinLength"/>).
    /// </summary>
    public async Task<RoleMemberPage> MembersAsync(ClaimsPrincipal actor, string roleId, string? term, int page, CancellationToken ct = default)
    {
        if (BuiltInRoles.HasImplicitMembers(roleId) || !await MayReadAsync(actor, ct))
        {
            return new RoleMemberPage([], 0);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = db.Users.AsNoTracking().Where(u => db.UserRoles.Any(ur => ur.RoleId == roleId && ur.UserId == u.Id));
        if (UserSearch.NormalizeTerm(term) is { } normalized)
        {
            query = query.Matching(normalized);
        }

        var total = await query.CountAsync(ct);
        var members = await query
            .OrderBy(u => u.UserName)
            .Skip(Math.Max(page, 0) * MemberPageSize)
            .Take(MemberPageSize)
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName, u.Email })
            .ToListAsync(ct);
        return new RoleMemberPage(members.Select(m => new RoleMember(m.Id, m.UserName ?? "", FullName(m.FirstName, m.LastName), m.Email)).ToList(), total);
    }

    /// <summary>Creates (<paramref name="id"/> null) or updates a role's name and permissions.</summary>
    public async Task<RoleResult> SaveAsync(ClaimsPrincipal actor, string? id, string name, IEnumerable<string> permissions, CancellationToken ct = default)
    {
        if (!await HoldsAsync(actor, Permissions.ManageRoles, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.NotPermitted);
        }

        name = RoleRules.NormalizeName(name);
        if (RoleRules.ValidateName(name) is { } nameIssue)
        {
            return RoleResult.Fail(nameIssue);
        }

        var normalized = normalizer.NormalizeName(name);
        var selected = RoleRules.FilterPermissions(permissions);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        IdentityRole? role = null;
        if (id is not null)
        {
            role = await db.Roles.FirstOrDefaultAsync(r => r.Id == id, ct);
            if (role is null)
            {
                return RoleResult.Fail(RoleIssueCodes.RoleNotFound);
            }

            // Built-in roles keep their name; only a role without all permissions may change its permissions.
            if (BuiltInRoles.Find(id) is { } builtIn && (builtIn.HoldsAllPermissions || name != builtIn.Name))
            {
                return RoleResult.Fail(RoleIssueCodes.BuiltInRole);
            }
        }

        if (await db.Roles.AnyAsync(r => r.NormalizedName == normalized && r.Id != id, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.NameInUse);
        }

        var existing = id is null
            ? []
            : await db.RoleClaims.Where(c => c.RoleId == id && c.ClaimType == Permissions.ClaimType).ToListAsync(ct);
        var oldPermissions = RoleRules.FilterPermissions(existing.Select(c => c.ClaimValue));
        if (!RoleRules.CanPassOn(await ActorPermissionsAsync(actor, ct), selected.Union(oldPermissions)))
        {
            return RoleResult.Fail(RoleIssueCodes.MissingPermissions);
        }

        var oldName = role?.Name;
        if (role is null)
        {
            role = new IdentityRole(name) { Id = Guid.NewGuid().ToString(), NormalizedName = normalized };
            db.Roles.Add(role);
        }
        else
        {
            role.Name = name;
            role.NormalizedName = normalized;
            role.ConcurrencyStamp = Guid.NewGuid().ToString();
        }

        db.RoleClaims.RemoveRange(existing.Where(c => !selected.Contains(c.ClaimValue ?? "")));
        foreach (var permission in selected.Except(oldPermissions))
        {
            db.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = role.Id, ClaimType = Permissions.ClaimType, ClaimValue = permission });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var subject = RoleSubject(role.Id, name);
        if (id is null)
        {
            await RecordAsync(actor, EventTypes.Roles.Created, subject, new() { [EventDetailKeys.Permissions] = Join(selected) });
        }
        else
        {
            if (oldName != name)
            {
                await RecordAsync(actor, EventTypes.Roles.Renamed, subject, new() { [EventDetailKeys.OldName] = oldName ?? "" });
            }

            var added = selected.Except(oldPermissions).ToList();
            var removed = oldPermissions.Except(selected).ToList();
            if (added.Count > 0 || removed.Count > 0)
            {
                await RecordAsync(actor, EventTypes.Roles.PermissionsChanged, subject, new()
                {
                    [EventDetailKeys.AddedPermissions] = Join(added),
                    [EventDetailKeys.RemovedPermissions] = Join(removed),
                });
            }
        }

        return RoleResult.Ok(role.Id);
    }

    /// <summary>
    /// Deletes a role and its assignments. Built-in roles cannot be deleted,
    /// nor a role a resource uses for booking access, self-booking or a role schedule.
    /// </summary>
    public async Task<RoleResult> DeleteAsync(ClaimsPrincipal actor, string id, CancellationToken ct = default)
    {
        if (!await HoldsAsync(actor, Permissions.ManageRoles, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.NotPermitted);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (role is null)
        {
            return RoleResult.Fail(RoleIssueCodes.RoleNotFound);
        }

        if (BuiltInRoles.IsBuiltIn(role.Id))
        {
            return RoleResult.Fail(RoleIssueCodes.BuiltInRole);
        }

        if (!RoleRules.CanPassOn(await ActorPermissionsAsync(actor, ct), await RolePermissionsAsync(db, role, ct)))
        {
            return RoleResult.Fail(RoleIssueCodes.MissingPermissions);
        }

        int members;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            if (await UsagesAsync(db, id, ct) is { Count: > 0 } usages)
            {
                return RoleResult.Fail(RoleIssueCodes.RoleUsedByResource, string.Join(", ", usages));
            }

            try
            {
                members = await db.UserRoles.Where(ur => ur.RoleId == id).ExecuteDeleteAsync(ct);
                await db.RoleClaims.Where(c => c.RoleId == id).ExecuteDeleteAsync(ct);
                await db.Roles.Where(r => r.Id == id).ExecuteDeleteAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (System.Data.Common.DbException)
            {
                // ExecuteDelete reports constraint errors as DbException, not DbUpdateException.
                // A resource started using the role between the check and the delete; the restricting foreign key fired.
                await tx.RollbackAsync(ct);
                if (await UsagesAsync(db, id, ct) is not { Count: > 0 } used)
                {
                    throw;
                }

                return RoleResult.Fail(RoleIssueCodes.RoleUsedByResource, string.Join(", ", used));
            }
        }

        await RecordAsync(actor, EventTypes.Roles.Deleted, RoleSubject(role.Id, role.Name),
            new() { [EventDetailKeys.Members] = members.ToString(System.Globalization.CultureInfo.InvariantCulture) });
        return RoleResult.Ok();
    }

    /// <summary>
    /// Names of resource groups and resources (booking access, role schedule), option values ("Option: Value") and events that have not ended (registration
    /// access, completion roles) that use the role.
    /// </summary>
    private async Task<List<string>> UsagesAsync(ApplicationDbContext db, string roleId, CancellationToken ct)
    {
        var groups = await db.ResourceGroups
            .Where(g => g.AccessRoles.Any(x => x.RoleId == roleId) || g.RoleSchedules.Any(x => x.RoleId == roleId))
            .OrderBy(g => g.Name)
            .Select(g => g.Name)
            .ToListAsync(ct);
        var resources = await db.Resources
            .Where(r => r.OwnAccessRoles.Any(x => x.RoleId == roleId) || r.OwnRoleSchedules.Any(x => x.RoleId == roleId))
            .OrderBy(r => r.Name)
            .Select(r => r.Name)
            .ToListAsync(ct);
        var values = await db.ResourceOptionValueRoles
            .Where(x => x.RoleId == roleId)
            .Join(db.ResourceOptionValues, x => x.ValueId, v => v.Id, (_, v) => v)
            .Join(db.ResourceOptions, v => v.OptionId, o => o.Id, (v, o) => o.Name + ": " + v.Name)
            .OrderBy(n => n)
            .ToListAsync(ct);
        var now = clock.Now;
        var eventList = await db.Events
            .Where(e => e.End > now && (e.CompletionRoles.Any(r => r.RoleId == roleId) || e.RegistrationRoles.Any(r => r.RoleId == roleId)))
            .OrderBy(e => e.Start)
            .Select(e => e.Name)
            .ToListAsync(ct);
        return [.. groups, .. resources, .. values, .. eventList];
    }

    /// <summary>
    /// Users matching <paramref name="term"/> (see <see cref="UserSearch"/>), excluding members of the role.
    /// Empty for terms shorter than <see cref="SearchMinLength"/>.
    /// </summary>
    public async Task<List<RoleMember>> SearchUsersAsync(ClaimsPrincipal actor, string roleId, string? term, CancellationToken ct = default)
    {
        if (UserSearch.NormalizeTerm(term) is not { } normalized || BuiltInRoles.HasImplicitMembers(roleId)
            || !await HoldsAsync(actor, Permissions.ManageRoleMembers, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var users = await db.Users.AsNoTracking()
            .Where(u => !db.UserRoles.Any(ur => ur.RoleId == roleId && ur.UserId == u.Id))
            .Matching(normalized)
            .OrderBy(u => u.UserName)
            .Take(SearchMaxResults)
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName, u.Email })
            .ToListAsync(ct);
        return users.Select(u => new RoleMember(u.Id, u.UserName ?? "", FullName(u.FirstName, u.LastName), u.Email)).ToList();
    }

    public async Task<RoleResult> AddMemberAsync(ClaimsPrincipal actor, string roleId, string userId, CancellationToken ct = default)
    {
        if (!await HoldsAsync(actor, Permissions.ManageRoleMembers, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.NotPermitted);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roleId, ct);
        if (role is null)
        {
            return RoleResult.Fail(RoleIssueCodes.RoleNotFound);
        }

        if (await CheckPassOnAsync(actor, db, role, ct) is { } issue)
        {
            return RoleResult.Fail(issue);
        }

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return RoleResult.Fail(RoleIssueCodes.UserNotFound);
        }

        if (await db.UserRoles.AnyAsync(ur => ur.RoleId == roleId && ur.UserId == userId, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.AlreadyMember);
        }

        db.UserRoles.Add(new IdentityUserRole<string> { RoleId = roleId, UserId = userId });
        await db.SaveChangesAsync(ct);

        await RecordAsync(actor, EventTypes.Roles.MemberAdded, EventSubject.User(user), new() { [EventDetailKeys.Role] = role.Name ?? "" });
        return RoleResult.Ok();
    }

    /// <summary>Removes a member. Rejects removing the last active member of <see cref="BuiltInRoles.Administrator"/>.</summary>
    public async Task<RoleResult> RemoveMemberAsync(ClaimsPrincipal actor, string roleId, string userId, CancellationToken ct = default)
    {
        if (!await HoldsAsync(actor, Permissions.ManageRoleMembers, ct))
        {
            return RoleResult.Fail(RoleIssueCodes.NotPermitted);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roleId, ct);
        if (role is null)
        {
            return RoleResult.Fail(RoleIssueCodes.RoleNotFound);
        }

        if (await CheckPassOnAsync(actor, db, role, ct) is { } issue)
        {
            return RoleResult.Fail(issue);
        }

        var userName = await db.Users.Where(u => u.Id == userId).Select(u => u.UserName).FirstOrDefaultAsync(ct) ?? userId;

        // The transaction takes the write lock (WriteLock), so concurrent removals are serialized.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var removed = await db.UserRoles.Where(ur => ur.RoleId == roleId && ur.UserId == userId).ExecuteDeleteAsync(ct);
        if (removed == 0)
        {
            return RoleResult.Ok();
        }

        if (role.Id == BuiltInRoles.AdministratorId && !await db.AnyActiveAdministratorAsync(ct))
        {
            await tx.RollbackAsync(ct);
            return RoleResult.Fail(RoleIssueCodes.LastAdministrator);
        }

        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Roles.MemberRemoved, new EventSubject(SubjectTypes.User, userId, userName),
            new() { [EventDetailKeys.Role] = role.Name ?? "" });
        return RoleResult.Ok();
    }

    /// <summary>Permissions the acting user may pass on through roles (the permissions they hold).</summary>
    public async Task<IReadOnlySet<string>> ActorPermissionsAsync(ClaimsPrincipal actor, CancellationToken ct = default) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId
            ? await permissionStore.GetPermissionsAsync(userId, ct)
            : new HashSet<string>();

    /// <summary>
    /// Why the acting user may not add or remove members of the role (<see cref="RoleIssueCodes"/>), or null if they may.
    /// </summary>
    public async Task<string?> MemberChangeIssueAsync(ClaimsPrincipal actor, string roleId, CancellationToken ct = default) =>
        (await MemberChangeIssuesAsync(actor, [roleId], ct))[roleId];

    /// <summary>
    /// For each role id, why the acting user may not add or remove its members (<see cref="RoleIssueCodes"/>), or null if they may.
    /// Loads the acting user's permissions and the roles' permissions once.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, string?>> MemberChangeIssuesAsync(ClaimsPrincipal actor, IReadOnlyCollection<string> roleIds,
        CancellationToken ct = default)
    {
        if (!await HoldsAsync(actor, Permissions.ManageRoleMembers, ct))
        {
            return roleIds.Distinct().ToDictionary(id => id, _ => (string?)RoleIssueCodes.NotPermitted);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roles = await db.Roles.AsNoTracking().Where(r => roleIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        var context = await PassOnContextAsync(actor, db, roles.Keys, ct);
        return roleIds.Distinct().ToDictionary(id => id,
            id => roles.TryGetValue(id, out var role) ? CheckPassOn(context, role) : RoleIssueCodes.RoleNotFound);
    }

    /// <summary>Ids of the roles whose members the acting user may change (see <see cref="MemberChangeIssueAsync"/>).</summary>
    public async Task<IReadOnlySet<string>> ChangeableRoleIdsAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var ids = await db.Roles.Select(r => r.Id).ToListAsync(ct);
        var issues = await MemberChangeIssuesAsync(actor, ids, ct);
        return issues.Where(i => i.Value is null).Select(i => i.Key).ToHashSet();
    }

    /// <summary>What the pass-on rule needs to know about the acting user and the checked roles.</summary>
    private sealed record PassOnContext(
        bool IsAdministrator,
        IReadOnlySet<string> ActorPermissions,
        ILookup<string, string> RolePermissions);

    private async Task<PassOnContext> PassOnContextAsync(ClaimsPrincipal actor, ApplicationDbContext db, IReadOnlyCollection<string> roleIds,
        CancellationToken ct)
    {
        var claims = await db.RoleClaims.Where(c => roleIds.Contains(c.RoleId) && c.ClaimType == Permissions.ClaimType)
            .Select(c => new { c.RoleId, c.ClaimValue }).ToListAsync(ct);
        return new PassOnContext(await IsAdministratorAsync(actor, ct), await ActorPermissionsAsync(actor, ct),
            claims.ToLookup(c => c.RoleId, c => c.ClaimValue ?? ""));
    }

    private async Task<string?> CheckPassOnAsync(ClaimsPrincipal actor, ApplicationDbContext db, IdentityRole role, CancellationToken ct) =>
        CheckPassOn(await PassOnContextAsync(actor, db, [role.Id], ct), role);

    private static string? CheckPassOn(PassOnContext context, IdentityRole role)
    {
        if (BuiltInRoles.HasImplicitMembers(role.Id))
        {
            return RoleIssueCodes.ImplicitMembers;
        }

        if (BuiltInRoles.HoldsAllPermissions(role.Id))
        {
            return context.IsAdministrator ? null : RoleIssueCodes.AdministratorsOnly;
        }

        if (!RoleRules.CanPassOn(context.ActorPermissions, RoleRules.FilterPermissions(context.RolePermissions[role.Id])))
        {
            return RoleIssueCodes.MissingPermissions;
        }

        return null;
    }

    private static async Task<IReadOnlyList<string>> RolePermissionsAsync(ApplicationDbContext db, IdentityRole role, CancellationToken ct) =>
        BuiltInRoles.HoldsAllPermissions(role.Id)
            ? Permissions.All
            : RoleRules.FilterPermissions(await db.RoleClaims
                .Where(c => c.RoleId == role.Id && c.ClaimType == Permissions.ClaimType).Select(c => c.ClaimValue).ToListAsync(ct));

    /// <summary>True if the acting user may create, change and delete roles (<see cref="Permissions.ManageRoles"/>).</summary>
    public Task<bool> CanManageRolesAsync(ClaimsPrincipal actor, CancellationToken ct = default) => HoldsAsync(actor, Permissions.ManageRoles, ct);

    private async Task<bool> MayReadAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        await HoldsAsync(actor, Permissions.ManageRoles, ct) || await HoldsAsync(actor, Permissions.ManageRoleMembers, ct);

    private async Task<bool> HoldsAsync(ClaimsPrincipal actor, string permission, CancellationToken ct) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId && await permissionStore.HasPermissionAsync(userId, permission, ct);

    /// <summary>True if the acting user is a member of <see cref="BuiltInRoles.Administrator"/>.</summary>
    public async Task<bool> IsAdministratorAsync(ClaimsPrincipal actor, CancellationToken ct = default) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId && await permissionStore.IsAdministratorAsync(userId, ct);

    private Task RecordAsync(ClaimsPrincipal actor, string type, EventSubject subject, Dictionary<string, string> details) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Roles, type, EventActor.From(actor), subject, details));

    private static EventSubject RoleSubject(string id, string? name) => new(SubjectTypes.Role, id, name ?? id);

    private static string Join(IEnumerable<string> values) => string.Join(", ", values);

    private static string? FullName(string? first, string? last) => UserSearch.FullName(first, last);
}
