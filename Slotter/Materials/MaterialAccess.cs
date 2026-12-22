using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;

namespace Slotter.Materials;

/// <summary>Permission checks and user names shared by the material services.</summary>
internal static class MaterialAccess
{
    /// <summary>Whether <paramref name="actor"/> holds at least one of <paramref name="anyOf"/>.</summary>
    public static async Task<bool> MayAsync(this PermissionStore permissions, ClaimsPrincipal actor, CancellationToken ct, params string[] anyOf)
    {
        if (actor.UserId() is not { Length: > 0 } userId)
        {
            return false;
        }

        foreach (var permission in anyOf)
        {
            if (await permissions.HasPermissionAsync(userId, permission, ct))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The existing accounts of <paramref name="ids"/> by id.</summary>
    public static async Task<Dictionary<string, BookingPerson>> PeopleAsync(ApplicationDbContext db, IEnumerable<string?> ids, CancellationToken ct)
    {
        var list = ids.OfType<string>().Distinct().ToList();
        return await db.Users.AsNoTracking().Where(u => list.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName)), ct);
    }
}
