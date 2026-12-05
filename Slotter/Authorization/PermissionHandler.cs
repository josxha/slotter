using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Authorization;

/// <summary>Met if the user holds <see cref="Permission"/> or one of <see cref="Alternatives"/>.</summary>
public sealed record PermissionRequirement(string Permission, params string[] Alternatives) : IAuthorizationRequirement
{
    public IEnumerable<string> Any => Alternatives.Prepend(Permission);
}

/// <summary>Answers whether a user holds a permission, read from the database.</summary>
public sealed class PermissionStore(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    public async Task<bool> HasPermissionAsync(string userId, string permission, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r)
            .AnyAsync(r => r.NormalizedName == Roles.NormalizedAdministrator
                           || db.RoleClaims.Any(c => c.RoleId == r.Id && c.ClaimType == Permissions.ClaimType && c.ClaimValue == permission), ct);
    }

    /// <summary>All permissions the user holds through roles; every catalog permission for administrators.</summary>
    public async Task<IReadOnlySet<string>> GetPermissionsAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roles = await db.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => new { r.Id, r.NormalizedName })
            .ToListAsync(ct);
        if (roles.Any(r => r.NormalizedName == Roles.NormalizedAdministrator))
        {
            return Permissions.All.ToHashSet();
        }

        var roleIds = roles.Select(r => r.Id).ToList();
        var values = await db.RoleClaims
            .Where(c => roleIds.Contains(c.RoleId) && c.ClaimType == Permissions.ClaimType)
            .Select(c => c.ClaimValue)
            .ToListAsync(ct);
        return RoleRules.FilterPermissions(values).ToHashSet();
    }

    public async Task<bool> IsAdministratorAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r)
            .AnyAsync(r => r.NormalizedName == Roles.NormalizedAdministrator, ct);
    }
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

/// <summary>Grants <see cref="PermissionRequirement"/> if one of the user's roles holds the permission or an alternative.</summary>
public sealed class PermissionHandler(PermissionStore store, PermissionCache cache) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return;
        }

        foreach (var permission in requirement.Any)
        {
            if (!cache.TryGet(userId, permission, out var granted))
            {
                granted = await store.HasPermissionAsync(userId, permission);
                cache.Set(userId, permission, granted);
            }

            if (granted)
            {
                context.Succeed(requirement);
                return;
            }
        }
    }
}
