namespace Slotter.OpeningHours;

/// <summary>
/// Half-open interval [Start, End) within one day, in minutes since midnight (0–1440).
/// </summary>
public readonly record struct TimeWindow(int StartMinute, int EndMinute)
{
    public const int MinutesPerDay = 1440;

    public bool IsValid => StartMinute >= 0 && EndMinute <= MinutesPerDay && StartMinute < EndMinute;

    /// <summary>True if both windows share at least one minute. Touching windows do not overlap.</summary>
    public bool Overlaps(TimeWindow other) => StartMinute < other.EndMinute && other.StartMinute < EndMinute;

    public bool Contains(int startMinute, int endMinute) => StartMinute <= startMinute && endMinute <= EndMinute;

    /// <summary>Sorts windows and merges overlapping or touching ones.</summary>
    public static List<TimeWindow> Normalize(IEnumerable<TimeWindow> windows)
    {
        var result = new List<TimeWindow>();
        foreach (var w in windows.Where(w => w.StartMinute < w.EndMinute).OrderBy(w => w.StartMinute))
        {
            if (result.Count > 0 && w.StartMinute <= result[^1].EndMinute)
            {
                var last = result[^1];
                result[^1] = last with { EndMinute = Math.Max(last.EndMinute, w.EndMinute) };
            }
            else
            {
                result.Add(w);
            }
        }

        return result;
    }

    /// <summary>Intersection of two window sets, normalized.</summary>
    public static List<TimeWindow> Intersect(IEnumerable<TimeWindow> a, IEnumerable<TimeWindow> b)
    {
        var right = Normalize(b);
        var result = new List<TimeWindow>();
        foreach (var x in Normalize(a))
        {
            foreach (var y in right)
            {
                var start = Math.Max(x.StartMinute, y.StartMinute);
                var end = Math.Min(x.EndMinute, y.EndMinute);
                if (start < end)
                {
                    result.Add(new TimeWindow(start, end));
                }
            }
        }

        return Normalize(result);
    }

    /// <summary>Parts of <paramref name="a"/> not covered by <paramref name="b"/>, normalized.</summary>
    public static List<TimeWindow> Except(IEnumerable<TimeWindow> a, IEnumerable<TimeWindow> b)
    {
        var cut = Normalize(b);
        var result = new List<TimeWindow>();
        foreach (var x in Normalize(a))
        {
            var start = x.StartMinute;
            foreach (var y in cut.Where(y => y.Overlaps(x)))
            {
                if (y.StartMinute > start)
                {
                    result.Add(new TimeWindow(start, y.StartMinute));
                }

                start = Math.Max(start, y.EndMinute);
            }

            if (start < x.EndMinute)
            {
                result.Add(new TimeWindow(start, x.EndMinute));
            }
        }

        return result;
    }

    /// <summary>"HH:mm"; the end of the day (1440) is shown as "00:00" like the start.</summary>
    public static string FormatMinute(int minute)
    {
        minute %= MinutesPerDay;
        return $"{minute / 60:00}:{minute % 60:00}";
    }

    public override string ToString() => $"{FormatMinute(StartMinute)}–{FormatMinute(EndMinute)}";
}
