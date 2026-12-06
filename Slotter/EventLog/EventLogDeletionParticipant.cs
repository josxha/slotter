using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Events;
using Slotter.Users;

namespace Slotter.EventLog;

/// <summary>
/// Removes the name of a deleted account from the event log: as actor, as affected user, as <see cref="EventDetailKeys.UserName"/>
/// detail (matched by <see cref="EventDetailKeys.UserId"/>, or by the current name ignoring case for entries without id) and as
/// responsible user in event <see cref="EventDetailKeys.Changes"/> written before those only named the field. Ids stay, so the page
/// can show "deleted user" (<see cref="EventText"/>). Other details, such as member counts, hold no names.
/// </summary>
public sealed partial class EventLogDeletionParticipant : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        await db.EventLogEntries.Where(e => e.ActorUserId == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ActorName, (string?)null), ct);
        await db.EventLogEntries.Where(e => e.SubjectType == SubjectTypes.User && e.SubjectId == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.SubjectName, (string?)null), ct);

        // Details is a JSON column; json_extract finds candidate entries without loading the whole log.
        var name = user.UserName ?? "";
        var responsiblePattern = $"%{EventHistory.Responsible}: %";
        var candidates = await db.EventLogEntries
            .FromSql($"""
                SELECT * FROM EventLogEntries
                WHERE json_extract(Details, '$.UserId') = {user.Id}
                   OR lower(json_extract(Details, '$.UserName')) = lower({name})
                   OR json_extract(Details, '$.Changes') LIKE {responsiblePattern}
                """)
            .ToListAsync(ct);
        foreach (var entry in candidates)
        {
            var details = new Dictionary<string, string>(entry.Details);
            if (details.GetValueOrDefault(EventDetailKeys.UserId) == user.Id
                || string.Equals(details.GetValueOrDefault(EventDetailKeys.UserName), name, StringComparison.OrdinalIgnoreCase))
            {
                details[EventDetailKeys.UserName] = "";
            }

            if (details.TryGetValue(EventDetailKeys.Changes, out var changes))
            {
                details[EventDetailKeys.Changes] = WithoutResponsibleName(changes, name);
            }

            if (!details.SequenceEqual(entry.Details))
            {
                entry.Details = details;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>"Responsible: ben → anna" becomes "Responsible" if <paramref name="name"/> is one of the two.</summary>
    public static string WithoutResponsibleName(string changes, string name) =>
        ResponsibleChange().Replace(changes, m =>
            string.Equals(m.Groups[1].Value, name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(m.Groups[2].Value, name, StringComparison.OrdinalIgnoreCase)
                ? EventHistory.Responsible
                : m.Value);

    [GeneratedRegex(@"\bResponsible: ([^;]*?) → ([^;]*)")]
    private static partial Regex ResponsibleChange();
}
