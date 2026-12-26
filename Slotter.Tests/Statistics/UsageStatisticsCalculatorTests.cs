using Slotter.Statistics;

namespace Slotter.Tests.Statistics;

/// <summary>Aggregation rules of usage-statistics.</summary>
public sealed class UsageStatisticsCalculatorTests
{
    private const string Nozzle = "option:1";
    private const string Department = "user:department";

    private static readonly StatisticsResource Prusa = new(1, "Prusa MK4", 10, "3D printers");
    private static readonly StatisticsResource Bambu = new(2, "Bambu X1", 10, "3D printers");
    private static readonly StatisticsResource Laser = new(3, "Laser cutter", null, null);
    private static readonly StatisticsResource Saw = new(4, "Band saw", 20, "Wood shop");

    private static readonly StatisticsDimension[] Dimensions =
    [
        new(Nozzle, DimensionKind.Option, "Nozzle"),
        new(Department, DimensionKind.User, "Department"),
    ];

    private static int _id;

    private static StatisticsBooking B(StatisticsResource resource, string start, double hours, decimal total = 0,
        params (string Key, string? Value)[] values) =>
        new(++_id, resource.Id, DateTime.Parse(start), DateTime.Parse(start).AddHours(hours), total,
            values.ToDictionary(v => v.Key, v => new BookingDimensionValue(v.Value, v.Value)));

    private static UsageStatistics Calc(DateOnly from, DateOnly to, IEnumerable<StatisticsBooking> bookings,
        IReadOnlyDictionary<string, IReadOnlyList<string?>>? filters = null, params StatisticsResource[] resources) =>
        UsageStatisticsCalculator.Calculate(from, to, resources.Length == 0 ? [Prusa, Bambu, Laser, Saw] : resources, bookings, Dimensions,
            filters, StringComparer.OrdinalIgnoreCase);

    private static readonly DateOnly Dec1 = new(2026, 12, 1);

    [Fact]
    public void Default_period_is_the_30_days_that_end_today()
    {
        Assert.Equal((new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 24)),
            UsageStatisticsCalculator.Period(null, null, new DateOnly(2026, 12, 24)));
        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 24)),
            UsageStatisticsCalculator.Period(new DateOnly(2026, 12, 1), null, new DateOnly(2026, 12, 24)));
    }

    [Theory]
    [InlineData(92, StatisticsInterval.Day)]
    [InlineData(93, StatisticsInterval.Week)]
    [InlineData(120, StatisticsInterval.Week)]
    [InlineData(731, StatisticsInterval.Week)]
    [InlineData(732, StatisticsInterval.Month)]
    public void Interval_follows_period_length(int days, StatisticsInterval expected) =>
        Assert.Equal(expected, UsageStatisticsCalculator.IntervalFor(Dec1, Dec1.AddDays(days - 1)));

    [Fact]
    public void Hours_revenue_and_unused_resources()
    {
        var stats = Calc(Dec1, Dec1.AddDays(29), [B(Laser, "2026-12-02 10:00", 2, 20m), B(Laser, "2026-12-03 10:00", 1.5, 15m)]);

        Assert.Equal(new StatisticsMeasures(2, 3.5m, 35m), stats.Resources.Single(r => r.Name == "Laser cutter").Measures);
        Assert.Equal(StatisticsMeasures.Zero, stats.Resources.Single(r => r.Name == "Band saw").Measures);
        Assert.Equal(new StatisticsMeasures(2, 3.5m, 35m), stats.Total);
    }

    [Fact]
    public void Groups_sorted_by_name_with_no_group_last_and_sums()
    {
        var stats = Calc(Dec1, Dec1, [B(Prusa, "2026-12-01 09:00", 3), B(Bambu, "2026-12-01 09:00", 2)]);

        Assert.Equal(["3D printers", "Wood shop", null], stats.Groups.Select(g => g.Name));
        var printers = stats.Groups[0];
        Assert.Equal(["Bambu X1", "Prusa MK4"], printers.Resources.Select(r => r.Name));
        Assert.Equal(5m, printers.Measures.Hours);
    }

    [Fact]
    public void Daily_values_include_days_without_bookings()
    {
        var stats = Calc(Dec1, Dec1.AddDays(2), [B(Laser, "2026-12-01 10:00", 2), B(Laser, "2026-12-03 10:00", 3)]);

        Assert.Equal(StatisticsInterval.Day, stats.Interval);
        Assert.Equal([2m, 0m, 3m], stats.OverTime.Select(v => v.Hours));
    }

    [Fact]
    public void Weekly_values_start_on_monday_and_count_by_start()
    {
        // 2026-12-01 is a Tuesday; the first week starts on Monday 2026-11-30.
        var stats = Calc(Dec1, Dec1.AddDays(119), [B(Laser, "2026-12-06 23:00", 2), B(Laser, "2026-12-07 10:00", 1)]);

        Assert.Equal(StatisticsInterval.Week, stats.Interval);
        Assert.Equal(new DateOnly(2026, 11, 30), stats.OverTime[0].Start);
        Assert.Equal([2m, 1m], stats.OverTime.Take(2).Select(v => v.Hours));
    }

    [Fact]
    public void Monthly_values()
    {
        var stats = Calc(new DateOnly(2025, 1, 15), new DateOnly(2027, 1, 31), [B(Laser, "2025-01-20 10:00", 2)]);

        Assert.Equal(StatisticsInterval.Month, stats.Interval);
        Assert.Equal(new DateOnly(2025, 1, 1), stats.OverTime[0].Start);
        Assert.Equal(25, stats.OverTime.Count);
    }

    [Fact]
    public void Weekday_sums_by_start()
    {
        var stats = Calc(new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 13),
            [B(Laser, "2026-11-30 10:00", 2), B(Laser, "2026-12-07 10:00", 1)]);

        Assert.Equal([3m, 0, 0, 0, 0, 0, 0], stats.PerWeekday);
    }

    [Fact]
    public void Values_of_a_dimension_with_no_value_and_normalized_text()
    {
        var stats = Calc(Dec1, Dec1, [
            B(Prusa, "2026-12-01 09:00", 2, 0, (Nozzle, "0.4 mm"), (Department, "Physics")),
            B(Prusa, "2026-12-01 12:00", 1, 0, (Nozzle, "0.6 mm"), (Department, " physics ")),
            B(Laser, "2026-12-01 12:00", 1, 0, (Department, null)),
        ]);

        Assert.Equal([("0.4 mm", 1, 2m), ("0.6 mm", 1, 1m)], stats.Breakdowns[Nozzle].Select(v => (v.Label!, v.Bookings, v.Hours)));
        var departments = stats.Breakdowns[Department];
        Assert.Equal(2, departments.Count);
        Assert.Equal((2, 3m), (departments[0].Bookings, departments[0].Hours));
        Assert.Equal("physics", departments[0].Value, ignoreCase: true);
        Assert.Null(departments[1].Value);
    }

    [Fact]
    public void More_than_ten_values_are_summed_as_other()
    {
        var bookings = Enumerable.Range(1, 11).Select(i => B(Laser, "2026-12-01 09:00", i, 0, (Department, $"D{i}")));

        var departments = Calc(Dec1, Dec1, bookings).Breakdowns[Department];

        Assert.Equal(11, departments.Count);
        Assert.Equal("D11", departments[0].Value);
        Assert.True(departments[10].IsOther);
        Assert.Equal((1, 1m), (departments[10].Bookings, departments[10].Hours));
    }

    [Fact]
    public void Filters_combine_with_or_within_and_and_across_dimensions()
    {
        var bookings = new[]
        {
            B(Laser, "2026-12-01 09:00", 2, 0, (Department, "Physics")),
            B(Laser, "2026-12-01 12:00", 1, 0, (Department, "Biology")),
            B(Prusa, "2026-12-01 12:00", 4, 0, (Department, "Physics"), (Nozzle, "0.4 mm")),
            B(Prusa, "2026-12-01 16:00", 5, 0, (Department, null), (Nozzle, "0.4 mm")),
        };

        Assert.Equal(new StatisticsMeasures(1, 2m, 0), Calc(Dec1, Dec1, bookings, new Dictionary<string, IReadOnlyList<string?>>
            { [Department] = ["physics"] }).Resources.Single(r => r.Name == "Laser cutter").Measures);
        Assert.Equal(3, Calc(Dec1, Dec1, bookings, new Dictionary<string, IReadOnlyList<string?>>
            { [Department] = ["Physics", "Biology"] }).Total.Bookings);
        var both = Calc(Dec1, Dec1, bookings, new Dictionary<string, IReadOnlyList<string?>>
            { [Department] = ["Physics", null], [Nozzle] = ["0.4 mm"] });
        Assert.Equal(new StatisticsMeasures(2, 9m, 0), both.Total);
        Assert.Equal(4, both.Choices[Department].Sum(c => c.Bookings));
    }
}
