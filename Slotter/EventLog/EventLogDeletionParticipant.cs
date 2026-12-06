using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.EventLog;

/// <summary>
/// Removes the name of a deleted account from the event log: as actor, as affected user and as <see cref="EventDetailKeys.UserName"/>
/// detail. Ids stay, so the page can show "deleted user" (<see cref="EventText"/>). Other details, such as member counts, hold no names.
/// </summary>
public sealed class EventLogDeletionParticipant : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        await db.EventLogEntries.Where(e => e.ActorUserId == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ActorName, (string?)null), ct);
        await db.EventLogEntries.Where(e => e.SubjectType == SubjectTypes.User && e.SubjectId == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.SubjectName, (string?)null), ct);
        if (user.UserName is not { } name)
        {
            return;
        }

        // Details is a JSON column; json_extract finds entries that name the account without loading the whole log.
        var named = await db.EventLogEntries
            .FromSql($"SELECT * FROM EventLogEntries WHERE json_extract(Details, '$.UserName') = {name}")
            .ToListAsync(ct);
        foreach (var entry in named)
        {
            entry.Details = new Dictionary<string, string>(entry.Details) { [EventDetailKeys.UserName] = "" };
        }

        await db.SaveChangesAsync(ct);
    }
}
