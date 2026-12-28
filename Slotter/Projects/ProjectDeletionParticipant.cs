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
        await db.ProjectMembers.Where(m => m.UserId == user.Id).ExecuteDeleteAsync(ct);
        await db.ProjectVersions.Where(v => v.AuthorId == user.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.AuthorId, (string?)null), ct);
        var orphans = await db.Projects.Where(p => projectIds.Contains(p.Id) && !p.Members.Any()).Select(p => p.Id).ToListAsync(ct);
        await db.ProjectVersions.Where(v => orphans.Contains(v.ProjectId))
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.AuthorId, (string?)null), ct);
    }
}
