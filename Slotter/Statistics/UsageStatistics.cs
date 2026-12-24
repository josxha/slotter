namespace Slotter.Statistics;

/// <summary>Kind of a <see cref="StatisticsDimension"/>; also the prefix of its key.</summary>
public enum DimensionKind
{
    Option,
    Attribute,
    Field,
    User,
}

/// <summary>
/// A property bookings are broken down and filtered by. <see cref="Key"/> is stable in URLs: <c>option:&lt;id&gt;</c>,
/// <c>attribute:&lt;key&gt;</c>, <c>field:&lt;id&gt;</c> or <c>user:&lt;key&gt;</c>. <see cref="IsCheckbox"/> marks values
/// <c>true</c>/<c>false</c> that the UI shows as yes and no.
/// </summary>
public sealed record StatisticsDimension(string Key, DimensionKind Kind, string Label, bool IsCheckbox = false)
{
    public static string KeyOf(DimensionKind kind, string id) => $"{kind.ToString().ToLowerInvariant()}:{id}";
}

/// <summary>Selected scope: all resources, a group or one resource.</summary>
public sealed record StatisticsScope(int? GroupId = null, int? ResourceId = null)
{
    public static readonly StatisticsScope All = new();
}

/// <summary>
/// Input of the statistics. <see cref="From"/> and <see cref="To"/> are inclusive local dates; null means the default period.
/// <see cref="Filters"/> maps a dimension key to the accepted values; a null value accepts bookings without a value.
/// </summary>
public sealed record StatisticsQuery(
    DateOnly? From = null,
    DateOnly? To = null,
    StatisticsScope? Scope = null,
    IReadOnlyDictionary<string, IReadOnlyList<string?>>? Filters = null);

public enum StatisticsInterval
{
    Day,
    Week,
    Month,
}

public sealed record StatisticsMeasures(int Bookings, decimal Hours, decimal Revenue)
{
    public static readonly StatisticsMeasures Zero = new(0, 0, 0);

    public StatisticsMeasures Add(StatisticsMeasures other) => new(Bookings + other.Bookings, Hours + other.Hours, Revenue + other.Revenue);
}

public sealed record ResourceStatistics(int ResourceId, string Name, int? GroupId, StatisticsMeasures Measures);

/// <summary>Sum of a group's resources; <see cref="GroupId"/> null for resources without group.</summary>
public sealed record GroupStatistics(int? GroupId, string? Name, StatisticsMeasures Measures, IReadOnlyList<ResourceStatistics> Resources);

public sealed record TimeValue(DateOnly Start, decimal Hours);

/// <summary>
/// One value of a dimension. In <see cref="UsageStatistics.Choices"/> all values of the unfiltered bookings, sorted by label. <see cref="Value"/> is the stored value (null for "No value"); <see cref="Label"/> its display text
/// (null for "No value" and "Other"); <see cref="IsOther"/> marks the sum of values beyond <see cref="UsageStatisticsCalculator.MaxValues"/>.
/// </summary>
public sealed record DimensionValue(string? Value, string? Label, bool IsOther, int Bookings, decimal Hours);

public sealed record UsageStatistics(
    DateOnly From,
    DateOnly To,
    StatisticsInterval Interval,
    IReadOnlyList<GroupStatistics> Groups,
    StatisticsMeasures Total,
    IReadOnlyList<TimeValue> OverTime,
    IReadOnlyList<decimal> PerWeekday,
    IReadOnlyList<StatisticsDimension> Dimensions,
    IReadOnlyDictionary<string, IReadOnlyList<DimensionValue>> Breakdowns,
    IReadOnlyDictionary<string, IReadOnlyList<DimensionValue>> Choices)
{
    public IEnumerable<ResourceStatistics> Resources => Groups.SelectMany(g => g.Resources);
}

/// <summary>Resource as seen by the statistics.</summary>
public sealed record StatisticsResource(int Id, string Name, int? GroupId, string? GroupName);

/// <summary>A value of a booking for a dimension: stored value and display label. A null value means "No value".</summary>
public sealed record BookingDimensionValue(string? Value, string? Label);

/// <summary>
/// A counted booking. <see cref="Values"/> holds an entry for each dimension that applies to the booking (option assigned to its
/// resource, field of its resource or group, every attribute and user attribute).
/// </summary>
public sealed record StatisticsBooking(
    int Id,
    int ResourceId,
    DateTime Start,
    DateTime End,
    decimal Total,
    IReadOnlyDictionary<string, BookingDimensionValue> Values)
{
    public decimal Hours => (decimal)(End - Start).TotalMinutes / 60m;
}
