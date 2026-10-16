using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Data;

namespace Slotter.Authorization;

// Uses a short-lived context per call (not the circuit-scoped one), so checks always see current assignments.
public sealed class PermissionService(
    IDbContextFactory<ApplicationDbContext> dbContextFactory,
    IOptions<IdentityOptions> identityOptions) : IPermissionService
{
    public async Task<bool> HasPermissionAsync(ClaimsPrincipal user, string permission,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return false;
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await QueryPermissionNames(db, userId).AnyAsync(name => name == permission, cancellationToken);
    }

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(ClaimsPrincipal user,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId(user);
        if (userId is null)
        {
            return new HashSet<string>();
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var names = await QueryPermissionNames(db, userId).Distinct().ToListAsync(cancellationToken);
        return names.ToHashSet(StringComparer.Ordinal);
    }

    private string? GetUserId(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true
            ? user.FindFirstValue(identityOptions.Value.ClaimsIdentity.UserIdClaimType)
            : null;

    private static IQueryable<string> QueryPermissionNames(ApplicationDbContext db, string userId) =>
        from userRole in db.UserRoles
        join rolePermission in db.RolePermissions on userRole.RoleId equals rolePermission.RoleId
        join permission in db.Permissions on rolePermission.PermissionId equals permission.Id
        where userRole.UserId == userId
        select permission.Name;
}
