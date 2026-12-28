using System.Globalization;
using System.Security.Claims;
using Slotter.EventLog;

namespace Slotter.BlockedTimes;

/// <summary>Field values of a blocked time for the event log; culture-independent.</summary>
/// <param name="Resources">Names, with the number of blocked instances unless all, e.g. "Prusa MK4 (1)".</param>
public sealed record BlockedTimeSnapshot(IReadOnlyList<string> Resources, DateTime Start, DateTime? End, string Reason)
{
    /// <param name="blockedTime">With resources loaded.</param>
    public static BlockedTimeSnapshot Of(BlockedTime blockedTime) => Of(blockedTime, blockedTime.Resources);

    /// <param name="rows">Rows of <paramref name="blockedTime"/> with their resources loaded.</param>
    public static BlockedTimeSnapshot Of(BlockedTime blockedTime, IEnumerable<BlockedTimeResource> rows) =>
        new(rows.Select(r => r.Instances is { } n ? $"{r.Resource!.Name} ({n.ToString(CultureInfo.InvariantCulture)})" : r.Resource!.Name)
            .Order(StringComparer.Ordinal).ToList(), blockedTime.Start, blockedTime.End, blockedTime.Reason);

    /// <summary>"Field: old → new" for each changed field; field names are the <see cref="BlockedTimeFields"/> codes.</summary>
    public static List<string> Changes(BlockedTimeSnapshot before, BlockedTimeSnapshot after)
    {
        var changes = new List<string>();
        Add(BlockedTimeFields.Resources, string.Join(", ", before.Resources), string.Join(", ", after.Resources));
        Add("Start", Time(before.Start), Time(after.Start));
        Add(BlockedTimeFields.End, before.End is { } be ? Time(be) : "–", after.End is { } ae ? Time(ae) : "–");
        Add(BlockedTimeFields.Reason, before.Reason, after.Reason);
        return changes;

        void Add(string field, string old, string @new)
        {
            if (old != @new)
            {
                changes.Add($"{field}: {old} → {@new}");
            }
        }

        static string Time(DateTime t) => t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}

/// <summary>Records blocked time events; used by the blocked time service and by resource deletion.</summary>
public static class BlockedTimeEvents
{
    public static Task RecordAsync(IEventRecorder events, ClaimsPrincipal actor, string type, int id, BlockedTimeSnapshot snapshot,
        List<string>? changes, CancellationToken ct)
    {
        var details = new Dictionary<string, string>
        {
            [EventDetailKeys.Interval] = BlockedTimeFormat.InvariantPeriod(snapshot.Start, snapshot.End),
            [EventDetailKeys.BlockReason] = snapshot.Reason,
        };
        if (changes is not null)
        {
            details[EventDetailKeys.Changes] = string.Join("; ", changes);
        }

        return events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Resources, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.BlockedTime, id.ToString(CultureInfo.InvariantCulture), string.Join(", ", snapshot.Resources)),
            details), ct);
    }
}
