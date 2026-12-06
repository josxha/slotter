using System.Globalization;
using System.Security.Claims;
using Slotter.BlockedTimes;
using Slotter.EventLog;

namespace Slotter.Events;

/// <summary>Field values of an event for the event log; culture-independent.</summary>
public sealed record EventSnapshot(
    string Name,
    DateTime Start,
    DateTime End,
    int? Places,
    decimal? Fee,
    string Responsible,
    IReadOnlyList<string> Resources,
    string Description)
{
    /// <param name="ev">With resources loaded.</param>
    /// <param name="resources">The resources to list; default all of <paramref name="ev"/>. Each with its resource loaded.</param>
    /// <param name="responsible">User name of the responsible user; empty if unknown.</param>
    public static EventSnapshot Of(Event ev, IEnumerable<EventResource>? resources = null, string responsible = "") =>
        new(ev.Name, ev.Start, ev.End, ev.Places, ev.Fee, responsible,
            (resources ?? ev.Resources).Select(Line).Order(StringComparer.Ordinal).ToList(), ev.Description ?? "");

    /// <summary>"Name (uses all)", "Name (blocks 2)".</summary>
    public static string Line(EventResource r) =>
        $"{r.Resource!.Name} ({(r.Mode == EventResourceMode.Use ? "uses" : "blocks")} {Count(r.Instances)})";

    /// <summary>"Field: old → new" for each changed field. The responsible user is compared only if both snapshots name one.</summary>
    public static List<string> Changes(EventSnapshot before, EventSnapshot after)
    {
        var changes = new List<string>();
        Add(EventFields.Name, before.Name, after.Name);
        Add(EventFields.Start, Time(before.Start), Time(after.Start));
        Add(EventFields.End, Time(before.End), Time(after.End));
        Add(EventFields.Places, before.Places?.ToString(CultureInfo.InvariantCulture) ?? "–", after.Places?.ToString(CultureInfo.InvariantCulture) ?? "–");
        Add(EventFields.Fee, before.Fee?.ToString("0.00", CultureInfo.InvariantCulture) ?? "–", after.Fee?.ToString("0.00", CultureInfo.InvariantCulture) ?? "–");
        if (before.Responsible.Length > 0 && after.Responsible.Length > 0)
        {
            Add(EventFields.Responsible, before.Responsible, after.Responsible);
        }

        Add(EventFields.Resources, string.Join(", ", before.Resources), string.Join(", ", after.Resources));
        if (before.Description != after.Description)
        {
            changes.Add(EventFields.Description);
        }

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

    private static string Count(int? n) => n?.ToString(CultureInfo.InvariantCulture) ?? "all";
}

/// <summary>Records event log entries for events; used by the event service and by resource deletion.</summary>
public static class EventLogEntries
{
    public static Task RecordAsync(IEventRecorder events, ClaimsPrincipal actor, string type, int id, EventSnapshot snapshot,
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
