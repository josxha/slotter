using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Authorization;

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

/// <summary>Grants a permission if one of the user's roles holds it or the user is an administrator.</summary>
/// <remarks>Reads the database on every check, so role changes apply without a new sign-in (FR-007).</remarks>
public sealed class PermissionHandler(IDbContextFactory<ApplicationDbContext> dbFactory)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var userId = context.User.Identity?.IsAuthenticated == true
            ? context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            : null;
        if (string.IsNullOrEmpty(userId))
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var granted = await db.UserRoles
            .Where(ur => ur.UserId == userId)
            .AnyAsync(ur => ur.RoleId == ApplicationRole.AdministratorId
                            || db.RoleClaims.Any(rc => rc.RoleId == ur.RoleId
                                                       && rc.ClaimType == Permissions.ClaimType
                                                       && rc.ClaimValue == requirement.Permission));
        if (granted)
        {
            context.Succeed(requirement);
        }
    }
}
