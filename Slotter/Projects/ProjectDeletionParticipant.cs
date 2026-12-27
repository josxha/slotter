using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Projects;

/// <summary>
/// A deleted account leaves the members of all projects; projects it owns or created stay and show "deleted user". Charges follow their
/// booking or registration (see the booking and registration participants).
/// </summary>
public sealed class ProjectDeletionParticipant : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        await db.ProjectMembers.Where(m => m.UserId == user.Id).ExecuteDeleteAsync(ct);
        await db.Projects.Where(p => p.OwnerId == user.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.OwnerId, (string?)null), ct);
        await db.Projects.Where(p => p.CreatedById == user.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.CreatedById, (string?)null), ct);
    }
}
