namespace Slotter.Statistics;

/// <summary>Period rules and aggregation of usage statistics; free of EF Core and UI code.</summary>
public static class UsageStatisticsCalculator
{
    /// <summary>Values shown per dimension; further values are summed as "Other".</summary>
    public const int MaxValues = 10;

    public const int DefaultDays = 30;

    /// <summary>Periods longer than this many days are shown per week.</summary>
    public const int MaxDailyDays = 92;

    /// <summary>Periods longer than this many days (2 years) are shown per month.</summary>
    public const int MaxWeeklyDays = 731;

    /// <summary>The period with defaults: the 30 days that end today, or that end at <paramref name="to"/>.</summary>
    public static (DateOnly From, DateOnly To) Period(DateOnly? from, DateOnly? to, DateOnly today)
    {
        var end = to ?? today;
        return (from ?? DateOnly.FromDayNumber(Math.Max(0, end.DayNumber + 1 - DefaultDays)), end);
    }

    public static StatisticsInterval IntervalFor(DateOnly from, DateOnly to) => (to.DayNumber - from.DayNumber + 1) switch
    {
        > MaxWeeklyDays => StatisticsInterval.Month,
        > MaxDailyDays => StatisticsInterval.Week,
        _ => StatisticsInterval.Day,
    };

    /// <summary>First day of the interval that contains <paramref name="day"/>; weeks start on Monday.</summary>
    public static DateOnly IntervalStart(DateOnly day, StatisticsInterval interval) => interval switch
    {
        StatisticsInterval.Week => day.AddDays(-(((int)day.DayOfWeek + 6) % 7)),
        StatisticsInterval.Month => new DateOnly(day.Year, day.Month, 1),
        _ => day,
    };

    /// <summary>Comparison form of a value: trimmed and case-insensitive; null for "No value".</summary>
    public static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();

    /// <summary>
    /// True if <paramref name="booking"/> passes all filters: for each filtered dimension the dimension applies to the booking and its
    /// value is one of the accepted values (OR within a dimension, AND across dimensions).
    /// </summary>
    public static bool Matches(StatisticsBooking booking, IReadOnlyDictionary<string, IReadOnlyList<string?>>? filters)
    {
        if (filters is null)
        {
            return true;
        }

        foreach (var (key, accepted) in filters)
        {
            if (accepted.Count == 0)
            {
                continue;
            }

            if (!booking.Values.TryGetValue(key, out var value))
            {
                return false;
            }

            var normalized = Normalize(value.Value);
            if (!accepted.Any(a => Normalize(a) == normalized))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Aggregates <paramref name="bookings"/> (counted bookings of the scope, not yet filtered) for <paramref name="resources"/> (the
    /// resources of the scope). Filters apply to every result.
    /// </summary>
    public static UsageStatistics Calculate(
        DateOnly from,
        DateOnly to,
        IReadOnlyList<StatisticsResource> resources,
        IEnumerable<StatisticsBooking> bookings,
        IReadOnlyList<StatisticsDimension> dimensions,
        IReadOnlyDictionary<string, IReadOnlyList<string?>>? filters,
        StringComparer nameComparer)
    {
        var all = bookings.ToList();
        var counted = all.Where(b => Matches(b, filters)).ToList();
        var interval = IntervalFor(from, to);

        var perResource = counted.GroupBy(b => b.ResourceId).ToDictionary(g => g.Key, g => Measure(g));
        var groups = resources
            .GroupBy(r => (r.GroupId, r.GroupName))
            .OrderBy(g => g.Key.GroupId is null)
            .ThenBy(g => g.Key.GroupName ?? "", nameComparer)
            .Select(g =>
            {
                var rows = g.OrderBy(r => r.Name, nameComparer)
                    .Select(r => new ResourceStatistics(r.Id, r.Name, r.GroupId, perResource.GetValueOrDefault(r.Id) ?? StatisticsMeasures.Zero))
                    .ToList();
                return new GroupStatistics(g.Key.GroupId, g.Key.GroupName,
                    rows.Aggregate(StatisticsMeasures.Zero, (sum, r) => sum.Add(r.Measures)), rows);
            })
            .ToList();
        var total = groups.Aggregate(StatisticsMeasures.Zero, (sum, g) => sum.Add(g.Measures));

        var hoursByInterval = counted.GroupBy(b => IntervalStart(DateOnly.FromDateTime(b.Start), interval))
            .ToDictionary(g => g.Key, g => g.Sum(b => b.Hours));
        var overTime = new List<TimeValue>();
        for (var start = IntervalStart(from, interval); start <= to; start = Next(start, interval))
        {
            overTime.Add(new TimeValue(start, hoursByInterval.GetValueOrDefault(start)));
        }

        var perWeekday = new decimal[7];
        foreach (var booking in counted)
        {
            perWeekday[((int)booking.Start.DayOfWeek + 6) % 7] += booking.Hours;
        }

        var breakdowns = dimensions.ToDictionary(d => d.Key, d => Top(Values(d.Key, counted, nameComparer)));
        var choices = dimensions.ToDictionary(d => d.Key, d => (IReadOnlyList<DimensionValue>)Values(d.Key, all, nameComparer)
            .OrderBy(v => v.Label is null).ThenBy(v => v.Label, nameComparer).ToList());
        return new UsageStatistics(from, to, interval, groups, total, overTime, perWeekday, dimensions, breakdowns, choices);
    }

    private static DateOnly Next(DateOnly start, StatisticsInterval interval) => interval switch
    {
        StatisticsInterval.Week => start.AddDays(7),
        StatisticsInterval.Month => start.AddMonths(1),
        _ => start.AddDays(1),
    };

    private static StatisticsMeasures Measure(IEnumerable<StatisticsBooking> bookings) =>
        bookings.Aggregate(StatisticsMeasures.Zero, (sum, b) => sum.Add(new StatisticsMeasures(1, b.Hours, b.Total)));

    private static List<DimensionValue> Values(string key, IEnumerable<StatisticsBooking> bookings, StringComparer nameComparer) =>
        bookings
            .Where(b => b.Values.ContainsKey(key))
            .GroupBy(b => Normalize(b.Values[key].Value) ?? "")
            .Select(g =>
            {
                var first = g.Select(b => b.Values[key]).OrderBy(v => v.Value, StringComparer.Ordinal).First();
                var noValue = g.Key.Length == 0;
                return new DimensionValue(noValue ? null : first.Value!.Trim(), noValue ? null : first.Label ?? first.Value!.Trim(), false,
                    g.Count(), g.Sum(b => b.Hours));
            })
            .OrderByDescending(v => v.Hours)
            .ThenByDescending(v => v.Bookings)
            .ThenBy(v => v.Label is null)
            .ThenBy(v => v.Label, nameComparer)
            .ToList();

    private static IReadOnlyList<DimensionValue> Top(List<DimensionValue> values)
    {
        if (values.Count <= MaxValues)
        {
            return values;
        }

        var rest = values.Skip(MaxValues).ToList();
        return [.. values.Take(MaxValues), new DimensionValue(null, null, true, rest.Sum(v => v.Bookings), rest.Sum(v => v.Hours))];
    }
}
