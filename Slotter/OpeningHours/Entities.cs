using System.ComponentModel.DataAnnotations;

namespace Slotter.OpeningHours;

/// <summary>Named opening hours: base weekly windows, seasonal periods, date overrides, validity and an optional parent.</summary>
public class Schedule
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;

    public int Id { get; set; }

    [MaxLength(NameMaxLength)]
    public string Name { get; set; } = "";

    /// <summary>Upper-case invariant form of <see cref="Name"/>; unique (FR-002).</summary>
    [MaxLength(NameMaxLength)]
    public string NormalizedName { get; set; } = "";

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    [MaxLength(DescriptionMaxLength)]
    public string? Description { get; set; }

    /// <summary>First valid day (inclusive). Null means unlimited.</summary>
    public DateOnly? ValidFrom { get; set; }

    /// <summary>Last valid day (inclusive). Null means unlimited.</summary>
    public DateOnly? ValidTo { get; set; }

    /// <summary>Schedule that limits this schedule. Effective hours are the intersection with the parent.</summary>
    public int? ParentId { get; set; }

    public Schedule? Parent { get; set; }

    /// <summary>Incremented on every save; detects concurrent edits.</summary>
    [ConcurrencyCheck]
    public int Version { get; set; }

    public List<WeeklyWindow> WeeklyWindows { get; set; } = [];

    public List<SeasonalPeriod> SeasonalPeriods { get; set; } = [];

    public List<DateOverride> Overrides { get; set; } = [];
}

/// <summary>Date range with its own weekly windows; replaces the base weekly windows on its dates.</summary>
public class SeasonalPeriod
{
    public const int NameMaxLength = 100;

    public int Id { get; set; }

    public int ScheduleId { get; set; }

    [MaxLength(NameMaxLength)]
    public string Name { get; set; } = "";

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public List<WeeklyWindow> WeeklyWindows { get; set; } = [];
}

/// <summary>Replaces the hours of a date range: closed when it has no windows.</summary>
public class DateOverride
{
    public const int ReasonMaxLength = 200;

    public int Id { get; set; }

    public int ScheduleId { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    [MaxLength(ReasonMaxLength)]
    public string? Reason { get; set; }

    public List<DayWindow> Windows { get; set; } = [];
}

/// <summary>Open window on a weekday, in minutes since midnight (end 1440 = 24:00).</summary>
public class WeeklyWindow
{
    public DayOfWeek DayOfWeek { get; set; }

    public int StartMinute { get; set; }

    public int EndMinute { get; set; }

    public TimeRange Range => new(StartMinute, EndMinute);
}

/// <summary>Open window on a single day, in minutes since midnight (end 1440 = 24:00).</summary>
public class DayWindow
{
    public int StartMinute { get; set; }

    public int EndMinute { get; set; }

    public TimeRange Range => new(StartMinute, EndMinute);
}
