using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Authorization;

public enum RoleOperationResult
{
    Success,
    Forbidden,
    NotFound,
    NameRequired,
    NameTooLong,
    NameTaken,
    ProtectedRole,
    PermissionNotGrantable
}

public sealed record RoleSummary(string Id, string Name, bool IsProtected, int UserCount, IReadOnlySet<string> Permissions);

/// <summary>
/// Role and role-permission administration. Every operation re-checks <see cref="Permissions.RolesManage"/> for
/// the current user on the server, independent of what the UI shows, and enforces the delegation rule:
/// a caller can only add or remove permissions they hold themselves.
/// </summary>
public sealed class RoleManagementService(
    IDbContextFactory<ApplicationDbContext> dbContextFactory,
    AuthenticationStateProvider authenticationStateProvider,
    IPermissionService permissionService,
    ILookupNormalizer normalizer,
    ILogger<RoleManagementService> logger)
{
    public const int MaxNameLength = 256;

    /// <summary>The permissions the current user may grant or revoke.</summary>
    public async Task<IReadOnlySet<string>> GetGrantablePermissionsAsync() =>
        await permissionService.GetPermissionsAsync(await GetUserAsync());

    public async Task<IReadOnlyList<RoleSummary>> GetRolesAsync()
    {
        if (!await CanManageAsync(await GetUserAsync()))
        {
            return [];
        }

        await using var db = await dbContextFactory.CreateDbContextAsync();
        var roles = await db.Roles.OrderBy(r => r.Name).Select(r => new { r.Id, r.Name }).ToListAsync();
        var userCounts = await db.UserRoles.GroupBy(ur => ur.RoleId)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count);
        var assignments = await (
                from rolePermission in db.RolePermissions
                join permission in db.Permissions on rolePermission.PermissionId equals permission.Id
                select new { rolePermission.RoleId, permission.Name })
            .ToListAsync();

        return roles.Select(r => new RoleSummary(
                r.Id,
                r.Name ?? "",
                IsProtected(r.Name),
                userCounts.GetValueOrDefault(r.Id),
                assignments.Where(a => a.RoleId == r.Id).Select(a => a.Name).ToHashSet(StringComparer.Ordinal)))
            .ToList();
    }

    public async Task<RoleOperationResult> CreateRoleAsync(string name)
    {
        var user = await GetUserAsync();
        if (!await CanManageAsync(user))
        {
            return RoleOperationResult.Forbidden;
        }

        name = name.Trim();
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var nameCheck = await ValidateNameAsync(db, name, exceptRoleId: null);
        if (nameCheck != RoleOperationResult.Success)
        {
            return nameCheck;
        }

        db.Roles.Add(new IdentityRole(name) { NormalizedName = normalizer.NormalizeName(name) });
        await db.SaveChangesAsync();
        Audit(user, "created", name);
        return RoleOperationResult.Success;
    }

    public async Task<RoleOperationResult> RenameRoleAsync(string roleId, string name)
    {
        var user = await GetUserAsync();
        if (!await CanManageAsync(user))
        {
            return RoleOperationResult.Forbidden;
        }

        name = name.Trim();
        await using var db = await dbContextFactory.CreateDbContextAsync();
        var role = await db.Roles.FindAsync(roleId);
        if (role is null)
        {
            return RoleOperationResult.NotFound;
        }

        if (IsProtected(role.Name))
        {
            return RoleOperationResult.ProtectedRole;
        }

        var nameCheck = await ValidateNameAsync(db, name, roleId);
        if (nameCheck != RoleOperationResult.Success)
        {
            return nameCheck;
        }

        var oldName = role.Name;
        role.Name = name;
        role.NormalizedName = normalizer.NormalizeName(name);
        role.ConcurrencyStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync();
        Audit(user, "renamed", oldName, $"to {name}");
        return RoleOperationResult.Success;
    }

    public async Task<RoleOperationResult> DeleteRoleAsync(string roleId)
    {
        var user = await GetUserAsync();
        if (!await CanManageAsync(user))
        {
            return RoleOperationResult.Forbidden;
        }

        await using var db = await dbContextFactory.CreateDbContextAsync();
        var role = await db.Roles.FindAsync(roleId);
        if (role is null)
        {
            return RoleOperationResult.NotFound;
        }

        if (IsProtected(role.Name))
        {
            return RoleOperationResult.ProtectedRole;
        }

        // Members and permission assignments are removed by cascade.
        db.Roles.Remove(role);
        await db.SaveChangesAsync();
        Audit(user, "deleted", role.Name);
        return RoleOperationResult.Success;
    }

    public async Task<RoleOperationResult> SetPermissionsAsync(string roleId, IReadOnlyCollection<string> permissions)
    {
        var user = await GetUserAsync();
        var grantable = await permissionService.GetPermissionsAsync(user);
        if (!grantable.Contains(Permissions.RolesManage))
        {
            return RoleOperationResult.Forbidden;
        }

        await using var db = await dbContextFactory.CreateDbContextAsync();
        var role = await db.Roles.FindAsync(roleId);
        if (role is null)
        {
            return RoleOperationResult.NotFound;
        }

        if (IsProtected(role.Name))
        {
            return RoleOperationResult.ProtectedRole;
        }

        var catalog = await db.Permissions.ToDictionaryAsync(p => p.Name, p => p.Id);
        var current = await (
                from rolePermission in db.RolePermissions
                join permission in db.Permissions on rolePermission.PermissionId equals permission.Id
                where rolePermission.RoleId == roleId
                select permission.Name)
            .ToListAsync();

        var target = permissions.ToHashSet(StringComparer.Ordinal);
        var added = target.Except(current).ToList();
        var removed = current.Except(target).ToList();
        if (added.Any(p => !catalog.ContainsKey(p)) || added.Concat(removed).Any(p => !grantable.Contains(p)))
        {
            return RoleOperationResult.PermissionNotGrantable;
        }

        if (added.Count == 0 && removed.Count == 0)
        {
            return RoleOperationResult.Success;
        }

        var removedIds = removed.Select(p => catalog[p]).ToList();
        db.RolePermissions.RemoveRange(
            await db.RolePermissions.Where(rp => rp.RoleId == roleId && removedIds.Contains(rp.PermissionId)).ToListAsync());
        db.RolePermissions.AddRange(added.Select(p => new RolePermission { RoleId = roleId, PermissionId = catalog[p] }));
        await db.SaveChangesAsync();
        Audit(user, "changed permissions of", role.Name,
            $"added [{string.Join(", ", added)}], removed [{string.Join(", ", removed)}]");
        return RoleOperationResult.Success;
    }

    private static bool IsProtected(string? roleName) =>
        string.Equals(roleName, RbacDefaults.AdminRole, StringComparison.OrdinalIgnoreCase);

    private async Task<RoleOperationResult> ValidateNameAsync(ApplicationDbContext db, string name, string? exceptRoleId)
    {
        if (name.Length == 0)
        {
            return RoleOperationResult.NameRequired;
        }

        if (name.Length > MaxNameLength)
        {
            return RoleOperationResult.NameTooLong;
        }

        var normalized = normalizer.NormalizeName(name);
        var taken = await db.Roles.AnyAsync(r => r.NormalizedName == normalized && r.Id != exceptRoleId);
        return taken ? RoleOperationResult.NameTaken : RoleOperationResult.Success;
    }

    private async Task<ClaimsPrincipal> GetUserAsync() =>
        (await authenticationStateProvider.GetAuthenticationStateAsync()).User;

    private Task<bool> CanManageAsync(ClaimsPrincipal user) =>
        permissionService.HasPermissionAsync(user, Permissions.RolesManage);

    // Structured audit entry in the application log; a persistent audit trail is a follow-up milestone.
    private void Audit(ClaimsPrincipal user, string action, string? role, string details = "") =>
        logger.LogInformation("Audit: {Actor} {Action} role {Role} {Details}", user.Identity?.Name, action, role, details);
}
