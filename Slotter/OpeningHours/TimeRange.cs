using System.Globalization;

namespace Slotter.OpeningHours;

/// <summary>Half-open range of minutes since midnight: [Start, End). End 1440 is 24:00.</summary>
public readonly record struct TimeRange(int Start, int End)
{
    public const int MinutesPerDay = 24 * 60;
    public const int Step = 5;

    public bool IsValid => Start >= 0 && End <= MinutesPerDay && End > Start
                           && Start % Step == 0 && End % Step == 0;

    /// <summary>True when both ranges share at least one minute; touching ranges do not overlap.</summary>
    public bool Overlaps(TimeRange other) => Start < other.End && other.Start < End;

    public override string ToString() => $"{Format(Start)}–{Format(End)}";

    public static string Format(int minute) =>
        string.Create(CultureInfo.InvariantCulture, $"{minute / 60:00}:{minute % 60:00}");

    /// <summary>Parses "HH:mm"; "24:00" is allowed.</summary>
    public static bool TryParseTime(string? text, out int minute)
    {
        minute = 0;
        var parts = text?.Trim().Split(':');
        if (parts is not { Length: 2 }
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var hours)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)
            || minutes > 59 || hours > 24 || (hours == 24 && minutes != 0))
        {
            return false;
        }

        minute = hours * 60 + minutes;
        return true;
    }

    /// <summary>Sorted, merged intersection of two sets of ranges.</summary>
    public static List<TimeRange> Intersect(IEnumerable<TimeRange> a, IEnumerable<TimeRange> b)
    {
        var result = new List<TimeRange>();
        var right = Normalize(b);
        foreach (var x in Normalize(a))
        {
            foreach (var y in right)
            {
                var start = Math.Max(x.Start, y.Start);
                var end = Math.Min(x.End, y.End);
                if (end > start)
                {
                    result.Add(new TimeRange(start, end));
                }
            }
        }

        return Normalize(result);
    }

    /// <summary>Parts of <paramref name="a"/> not covered by <paramref name="b"/>.</summary>
    public static List<TimeRange> Subtract(IEnumerable<TimeRange> a, IEnumerable<TimeRange> b)
    {
        var cover = Normalize(b);
        var result = new List<TimeRange>();
        foreach (var x in Normalize(a))
        {
            var start = x.Start;
            foreach (var y in cover.Where(y => y.End > start && y.Start < x.End))
            {
                if (y.Start > start)
                {
                    result.Add(new TimeRange(start, y.Start));
                }

                start = Math.Max(start, y.End);
            }

            if (start < x.End)
            {
                result.Add(new TimeRange(start, x.End));
            }
        }

        return result;
    }

    /// <summary>Sorts ranges and merges overlapping or touching ones.</summary>
    public static List<TimeRange> Normalize(IEnumerable<TimeRange> ranges)
    {
        var result = new List<TimeRange>();
        foreach (var r in ranges.OrderBy(r => r.Start))
        {
            if (result.Count > 0 && r.Start <= result[^1].End)
            {
                result[^1] = result[^1] with { End = Math.Max(result[^1].End, r.End) };
            }
            else
            {
                result.Add(r);
            }
        }

        return result;
    }
}
