using System.Globalization;

namespace Slotter.Events;

/// <summary>
/// Field values of an event as culture-independent lines for the history. Interval: start and end as <c>yyyy-MM-ddTHH:mm</c>;
/// places and fee: one line or none if not set; responsible: the user name; resources: <see cref="ResourceLine"/> per resource,
/// sorted by name; description and reason: one entry per line.
/// </summary>
public static class EventHistory
{
    public const string Name = EventFields.Name;
    public const string Interval = "Interval";
    public const string Places = EventFields.Places;
    public const string Fee = EventFields.Fee;
    public const string Responsible = EventFields.Responsible;
    public const string Resources = EventFields.Resources;
    public const string Description = EventFields.Description;
    public const string Reason = EventFields.Reason;

    public const string IntervalFormat = "yyyy-MM-dd'T'HH:mm";

    /// <summary>Fields compared on change, in display order. <see cref="Reason"/> only appears in cancelled entries.</summary>
    public static readonly IReadOnlyList<string> Fields = [Name, Interval, Places, Fee, Responsible, Resources, Description];

    /// <param name="ev">With resources and their resource loaded.</param>
    /// <param name="resources">The resources to list; default all of <paramref name="ev"/>.</param>
    /// <param name="responsible">User name of the responsible user; empty if unknown.</param>
    public static Dictionary<string, List<string>> Snapshot(Event ev, string responsible, IEnumerable<EventResource>? resources = null) => new()
    {
        [Name] = [ev.Name],
        [Interval] = [ev.Start.ToString(IntervalFormat, CultureInfo.InvariantCulture), ev.End.ToString(IntervalFormat, CultureInfo.InvariantCulture)],
        [Places] = ev.Places is { } places ? [places.ToString(CultureInfo.InvariantCulture)] : [],
        [Fee] = ev.Fee is { } fee ? [fee.ToString("0.00", CultureInfo.InvariantCulture)] : [],
        [Responsible] = responsible.Length > 0 ? [responsible] : [],
        [Resources] = (resources ?? ev.Resources).OrderBy(r => r.Resource!.Name, StringComparer.Ordinal).Select(ResourceLine).ToList(),
        [Description] = Lines(ev.Description),
    };

    /// <summary>The fields whose lines differ, in <see cref="Fields"/> order.</summary>
    public static List<EventFieldChange> Compare(Dictionary<string, List<string>> before, Dictionary<string, List<string>> after) =>
        Fields.Where(f => !before[f].SequenceEqual(after[f]))
            .Select(f => new EventFieldChange(f, before[f], after[f]))
            .ToList();

    /// <summary>The reason of a cancelled entry.</summary>
    public static List<EventFieldChange> Cancellation(string reason) => [new(Reason, [], Lines(reason))];

    /// <summary><c>use:all:Laser cutter</c>, <c>block:2:Prusa MK4</c>.</summary>
    public static string ResourceLine(EventResource r) =>
        $"{(r.Mode == EventResourceMode.Use ? "use" : "block")}:{r.Instances?.ToString(CultureInfo.InvariantCulture) ?? "all"}:{r.Resource!.Name}";

    /// <summary>Mode, instances (null = all) and name of a <see cref="ResourceLine"/>; null if the line has another format.</summary>
    public static (EventResourceMode Mode, int? Instances, string Name)? ParseResourceLine(string line)
    {
        var parts = line.Split(':', 3);
        if (parts.Length != 3 || parts[0] is not ("use" or "block"))
        {
            return null;
        }

        int? instances = parts[1] == "all" ? null : int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;
        return instances == -1 ? null : (parts[0] == "use" ? EventResourceMode.Use : EventResourceMode.Block, instances, parts[2]);
    }

    /// <summary>Parses an interval line; null if it is not in <see cref="IntervalFormat"/>.</summary>
    public static DateTime? ParseInterval(string line) =>
        DateTime.TryParseExact(line, IntervalFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

    private static List<string> Lines(string? text) =>
        string.IsNullOrEmpty(text) ? [] : text.ReplaceLineEndings("\n").Split('\n').ToList();
}
