using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Projects;

/// <summary>
/// A deleted account leaves all projects and its versions show "anonymous"; projects stay. Projects left without members get all version
/// authors removed.
/// </summary>
public sealed class ProjectDeletionParticipant : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        var projectIds = await db.ProjectMembers.Where(m => m.UserId == user.Id).Select(m => m.ProjectId).ToListAsync(ct);
        // Deleted here although the foreign key cascades, so the projects left without members can be found; the foreign key of
        // versions sets the user's own authorship to null.
        await db.ProjectMembers.Where(m => m.UserId == user.Id).ExecuteDeleteAsync(ct);
        var orphans = await db.Projects.Where(p => projectIds.Contains(p.Id) && !p.Members.Any()).Select(p => p.Id).ToListAsync(ct);
        await ProjectService.AnonymizeAsync(db, orphans, ct);
    }
}
