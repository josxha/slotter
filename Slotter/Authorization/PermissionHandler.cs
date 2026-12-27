using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Authorization;

/// <summary>Met if the user holds <paramref name="Permission"/> or, if given, <paramref name="Alternative"/>.</summary>
public sealed record PermissionRequirement(string Permission, string? Alternative = null) : IAuthorizationRequirement;

/// <summary>
/// Answers which roles and permissions a user holds, read from the database. Every user holds <see cref="BuiltInRoles.SignedInUsers"/>.
/// In a view as roles (view-as) the viewer holds the selected roles instead of their own; <c>Own</c> methods ignore the view.
/// </summary>
public sealed class PermissionStore(IDbContextFactory<ApplicationDbContext> dbFactory, ViewAs.CurrentView? currentView = null)
{
    /// <summary>Ids of all roles the user holds (<see cref="UserRoleQueries.RoleIdsOfAsync"/>), or the roles of the current view.</summary>
    public async Task<HashSet<string>> RoleIdsOfAsync(string userId, CancellationToken ct = default)
    {
        if (await ViewRolesAsync(userId) is { } viewRoles)
        {
            return viewRoles.ToHashSet();
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.RoleIdsOfAsync(userId, ct);
    }

    /// <summary>Whether the user holds <paramref name="permission"/> or a permission that grants it (see <see cref="Permissions.GrantedBy"/>).</summary>
    public async Task<bool> HasPermissionAsync(string userId, string permission, CancellationToken ct = default)
    {
        if (await ViewRolesAsync(userId) is { } viewRoles)
        {
            var held = await PermissionsOfRolesAsync(viewRoles, ct);
            return Permissions.GrantedBy(permission).Any(held.Contains);
        }

        return await HasOwnPermissionAsync(userId, permission, ct);
    }

    /// <summary><see cref="HasPermissionAsync"/> by the roles the user is a member of, ignoring a view.</summary>
    public async Task<bool> HasOwnPermissionAsync(string userId, string permission, CancellationToken ct = default)
    {
        var granting = Permissions.GrantedBy(permission);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        // Same membership as UserRoleQueries.RoleIdsOfAsync, as one query.
        var assigned = db.UserRoles.Where(ur => ur.UserId == userId).Select(ur => ur.RoleId);
        var account = db.Users.Any(u => u.Id == userId);
        return await assigned.AnyAsync(id => id == BuiltInRoles.AdministratorId, ct)
               || await db.RoleClaims.AnyAsync(c => ((c.RoleId == BuiltInRoles.SignedInUsersId && account) || assigned.Contains(c.RoleId))
                                                    && c.ClaimType == Permissions.ClaimType && granting.Contains(c.ClaimValue!), ct);
    }

    /// <summary>All permissions the user holds through roles; every catalog permission for administrators.</summary>
    public async Task<IReadOnlySet<string>> GetPermissionsAsync(string userId, CancellationToken ct = default) =>
        await ViewRolesAsync(userId) is { } viewRoles ? await PermissionsOfRolesAsync(viewRoles, ct) : await GetOwnPermissionsAsync(userId, ct);

    /// <summary><see cref="GetPermissionsAsync"/> by the roles the user is a member of, ignoring a view.</summary>
    public async Task<IReadOnlySet<string>> GetOwnPermissionsAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await PermissionsOfRolesAsync(await db.RoleIdsOfAsync(userId, ct), ct);
    }

    /// <summary>The union of the permissions of <paramref name="roleIds"/>; every catalog permission if one of them holds all.</summary>
    public async Task<IReadOnlySet<string>> PermissionsOfRolesAsync(IReadOnlyCollection<string> roleIds, CancellationToken ct = default)
    {
        if (roleIds.Any(BuiltInRoles.HoldsAllPermissions))
        {
            return Permissions.All.ToHashSet();
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var values = await db.RoleClaims
            .Where(c => roleIds.Contains(c.RoleId) && c.ClaimType == Permissions.ClaimType)
            .Select(c => c.ClaimValue)
            .ToListAsync(ct);
        return RoleRules.FilterPermissions(values).ToHashSet();
    }

    /// <summary>Whether the user holds <see cref="BuiltInRoles.Administrator"/>; in a view as roles, whether it is selected.</summary>
    public async Task<bool> IsAdministratorAsync(string userId, CancellationToken ct = default) =>
        await ViewRolesAsync(userId) is { } viewRoles
            ? viewRoles.Contains(BuiltInRoles.AdministratorId)
            : await IsOwnAdministratorAsync(userId, ct);

    /// <summary><see cref="IsAdministratorAsync"/> by membership, ignoring a view.</summary>
    public async Task<bool> IsOwnAdministratorAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.RoleId == BuiltInRoles.AdministratorId, ct);
    }

    private async Task<IReadOnlySet<string>?> ViewRolesAsync(string userId) =>
        currentView is null || string.IsNullOrEmpty(userId) ? null : await currentView.RoleIdsForAsync(userId);
}

/// <summary>
/// Short-lived cache of permission checks. Scoped: one per request or Blazor circuit.
/// Entries expire after <see cref="Lifetime"/> so changes reach open circuits.
/// </summary>
public sealed class PermissionCache(TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(5);

    private readonly Dictionary<(string UserId, string Permission), (bool Value, DateTimeOffset Expires)> _entries = new();
    private readonly Lock _lock = new();

    public bool TryGet(string userId, string permission, out bool value)
    {
        lock (_lock)
        {
            if (_entries.TryGetValue((userId, permission), out var entry) && entry.Expires > time.GetUtcNow())
            {
                value = entry.Value;
                return true;
            }
        }

        value = false;
        return false;
    }

    public void Set(string userId, string permission, bool value)
    {
        lock (_lock)
        {
            _entries[(userId, permission)] = (value, time.GetUtcNow() + Lifetime);
        }
    }
}

/// <summary>Grants <see cref="PermissionRequirement"/> if one of the user's roles holds the permission.</summary>
public sealed class PermissionHandler(PermissionStore store, PermissionCache cache) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return;
        }

        if (await HasAsync(userId, requirement.Permission) || (requirement.Alternative is { } alternative && await HasAsync(userId, alternative)))
        {
            context.Succeed(requirement);
        }
    }

    private async Task<bool> HasAsync(string userId, string permission)
    {
        if (!cache.TryGet(userId, permission, out var granted))
        {
            granted = await store.HasPermissionAsync(userId, permission);
            cache.Set(userId, permission, granted);
        }

        return granted;
    }
}
