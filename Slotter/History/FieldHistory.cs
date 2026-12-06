using System.Globalization;

namespace Slotter.History;

/// <summary>Line format shared by the booking and event histories: each field is stored as a list of culture-independent lines.</summary>
public static class FieldHistory
{
    public const string IntervalFormat = "yyyy-MM-dd'T'HH:mm";

    /// <summary>Start and end as two <see cref="IntervalFormat"/> lines.</summary>
    public static List<string> Interval(DateTime start, DateTime end) =>
        [start.ToString(IntervalFormat, CultureInfo.InvariantCulture), end.ToString(IntervalFormat, CultureInfo.InvariantCulture)];

    /// <summary>Parses an interval line; null if it is not in <see cref="IntervalFormat"/>.</summary>
    public static DateTime? ParseInterval(string line) =>
        DateTime.TryParseExact(line, IntervalFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

    /// <summary>Start and end of two interval lines; null if they are not.</summary>
    public static (DateTime Start, DateTime End)? ParseInterval(IReadOnlyList<string> lines) =>
        lines.Count == 2 && ParseInterval(lines[0]) is { } start && ParseInterval(lines[1]) is { } end ? (start, end) : null;

    /// <summary>One entry per line of <paramref name="text"/>; none if empty.</summary>
    public static List<string> Lines(string? text) =>
        string.IsNullOrEmpty(text) ? [] : text.ReplaceLineEndings("\n").Split('\n').ToList();

    /// <summary>A change per field of <paramref name="fields"/> whose lines differ, in that order.</summary>
    public static List<T> Compare<T>(IEnumerable<string> fields, Dictionary<string, List<string>> before, Dictionary<string, List<string>> after,
        Func<string, List<string>, List<string>, T> change) =>
        fields.Where(f => !before[f].SequenceEqual(after[f])).Select(f => change(f, before[f], after[f])).ToList();
}
