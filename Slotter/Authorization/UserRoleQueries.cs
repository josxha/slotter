using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Authorization;

/// <summary>Role membership including the implicit membership of every account in <see cref="BuiltInRoles.SignedInUsers"/>.</summary>
public static class UserRoleQueries
{
    /// <summary>Ids of all roles the user holds: assigned roles and <see cref="BuiltInRoles.SignedInUsersId"/>.</summary>
    public static async Task<HashSet<string>> RoleIdsOfAsync(this ApplicationDbContext db, string userId, CancellationToken ct = default)
    {
        var ids = await db.UserRoles.Where(ur => ur.UserId == userId).Select(ur => ur.RoleId).ToListAsync(ct);
        return [.. ids, BuiltInRoles.SignedInUsersId];
    }

    /// <summary>Whether the user holds one of <paramref name="roleIds"/>; for use inside queries.</summary>
    public static IQueryable<ApplicationUser> HoldingAnyOf(this IQueryable<ApplicationUser> users, ApplicationDbContext db, IReadOnlyCollection<string> roleIds) =>
        roleIds.Contains(BuiltInRoles.SignedInUsersId)
            ? users
            : users.Where(u => db.UserRoles.Any(r => r.UserId == u.Id && roleIds.Contains(r.RoleId)));
}
