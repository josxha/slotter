using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Events;

/// <summary>
/// Event history stores the responsible user as id, which shows "deleted user" once the account is gone. Entries written before
/// that hold the user name; this replaces the deleted account's name (ignoring case) with its id.
/// </summary>
public sealed class EventHistoryDeletionParticipant : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        if (user.UserName is not { } name)
        {
            return;
        }

        var pattern = $"%\"{EventHistory.Responsible}\"%";
        var changes = await db.EventChanges.FromSql($"""SELECT * FROM "EventChanges" WHERE "Fields"::text LIKE {pattern}""").ToListAsync(ct);
        foreach (var change in changes)
        {
            var fields = change.Fields.Select(f => f.Field == EventHistory.Responsible
                ? f with { Before = Replace(f.Before, name, user.Id), After = Replace(f.After, name, user.Id) }
                : f).ToList();
            if (!fields.SequenceEqual(change.Fields, EventFieldChangeComparer.Instance))
            {
                change.Fields = fields;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static List<string> Replace(IReadOnlyList<string> lines, string name, string id) =>
        lines.Select(l => string.Equals(l, name, StringComparison.OrdinalIgnoreCase) ? id : l).ToList();

    private sealed class EventFieldChangeComparer : IEqualityComparer<EventFieldChange>
    {
        public static readonly EventFieldChangeComparer Instance = new();

        public bool Equals(EventFieldChange? x, EventFieldChange? y) =>
            x is not null && y is not null && x.Field == y.Field && x.Before.SequenceEqual(y.Before) && x.After.SequenceEqual(y.After);

        public int GetHashCode(EventFieldChange obj) => obj.Field.GetHashCode(StringComparison.Ordinal);
    }
}
