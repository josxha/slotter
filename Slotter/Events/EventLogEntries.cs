using System.Globalization;
using System.Security.Claims;
using Slotter.BlockedTimes;
using Slotter.EventLog;

namespace Slotter.Events;

/// <summary>Name, period and resources of an event for event log details; culture-independent.</summary>
public sealed record EventSnapshot(string Name, DateTime Start, DateTime End, IReadOnlyList<string> Resources)
{
    /// <param name="ev">With resources loaded.</param>
    /// <param name="resources">The resources to list; default all of <paramref name="ev"/>. Each with its resource loaded.</param>
    public static EventSnapshot Of(Event ev, IEnumerable<EventResource>? resources = null) =>
        new(ev.Name, ev.Start, ev.End, (resources ?? ev.Resources).Select(Line).Order(StringComparer.Ordinal).ToList());

    /// <summary>"Name (uses all)", "Name (blocks 2)".</summary>
    public static string Line(EventResource r) =>
        $"{r.Resource!.Name} ({(r.Mode == EventResourceMode.Use ? "uses" : "blocks")} {r.Instances?.ToString(CultureInfo.InvariantCulture) ?? "all"})";
}

/// <summary>Records event log entries for events; used by the event service and by resource deletion.</summary>
public static class EventLogEntries
{
    public static Task RecordAsync(IEventRecorder events, ClaimsPrincipal? actor, string type, int id, EventSnapshot snapshot,
        List<string>? changes, CancellationToken ct, string? cancellationReason = null)
    {
        var details = new Dictionary<string, string>
        {
            [EventDetailKeys.Interval] = BlockedTimeFormat.InvariantPeriod(snapshot.Start, snapshot.End),
            [EventDetailKeys.Resources] = string.Join(", ", snapshot.Resources),
        };
        if (changes is not null)
        {
            details[EventDetailKeys.Changes] = string.Join("; ", changes);
        }

        if (cancellationReason is not null)
        {
            details[EventDetailKeys.CancellationReason] = cancellationReason;
        }

        return events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Resources, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.Event, id.ToString(CultureInfo.InvariantCulture), snapshot.Name), details), ct);
    }
}
