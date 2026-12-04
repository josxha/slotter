using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Authorization;

public static class AdministratorQueries
{
    /// <summary>
    /// True if at least one member of <see cref="Roles.Administrator"/> is not deactivated. Deactivated administrators do not count:
    /// only an active administrator can reactivate them.
    /// </summary>
    public static Task<bool> AnyActiveAdministratorAsync(this ApplicationDbContext db, CancellationToken ct = default) =>
        db.UserRoles
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.NormalizedName })
            .Where(x => x.NormalizedName == Roles.NormalizedAdministrator)
            .Join(db.Users, x => x.UserId, u => u.Id, (_, u) => u)
            .AnyAsync(u => !u.IsDeactivated, ct);
}
