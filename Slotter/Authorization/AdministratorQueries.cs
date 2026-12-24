using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Authorization;

public static class AdministratorQueries
{
    /// <summary>
    /// True if at least one member of <see cref="BuiltInRoles.Administrator"/> is not deactivated. Deactivated administrators do not count:
    /// only an active administrator can reactivate them.
    /// </summary>
    public static Task<bool> AnyActiveAdministratorAsync(this ApplicationDbContext db, CancellationToken ct = default) =>
        db.UserRoles
            .Where(ur => ur.RoleId == BuiltInRoles.AdministratorId)
            .Join(db.Users, ur => ur.UserId, u => u.Id, (_, u) => u)
            .AnyAsync(u => !u.IsDeactivated, ct);
}
