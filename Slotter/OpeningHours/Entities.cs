namespace Slotter.OpeningHours;

/// <summary>Colour of a schedule's open hours in the booking calendar (hues based on the colour-blind-safe Okabe–Ito palette).</summary>
public enum ScheduleColor
{
    Green,
    Blue,
    Yellow,
    Orange,
    Red,
    Purple,
}

/// <summary>Named opening hours with weekly windows, optional validity, exceptions and parent limit.</summary>
public class OpeningHoursSchedule
{
    public const int NameMaxLength = 100;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Trimmed, upper-case name for the unique index.</summary>
    public string NormalizedName { get; set; } = "";

    /// <summary>First valid date (inclusive). Null = no lower bound.</summary>
    public DateOnly? ValidFrom { get; set; }

    /// <summary>Last valid date (inclusive). Null = no upper bound.</summary>
    public DateOnly? ValidUntil { get; set; }

    public int? ParentScheduleId { get; set; }

    public OpeningHoursSchedule? ParentSchedule { get; set; }

    /// <summary>Background of the open hours in the booking calendar. Null = not highlighted.</summary>
    public ScheduleColor? Color { get; set; }

    public List<WeeklyTimeWindow> WeeklyWindows { get; set; } = [];

    public List<OpeningHoursException> Exceptions { get; set; } = [];

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public bool IsValidOn(DateOnly date) =>
        (ValidFrom is null || date >= ValidFrom) && (ValidUntil is null || date <= ValidUntil);

    public IEnumerable<TimeWindow> WindowsOf(DayOfWeek day) =>
        WeeklyWindows.Where(w => w.DayOfWeek == day).Select(w => w.Window);

    /// <summary>Exceptions covering <paramref name="date"/>, ordered by first window. Several only if all are open with disjoint windows.</summary>
    public List<OpeningHoursException> ExceptionsOn(DateOnly date) =>
        Exceptions.Where(e => e.Covers(date)).OrderBy(e => e.Windows.Count == 0 ? 0 : e.Windows.Min(w => w.StartMinute)).ToList();
}

public class WeeklyTimeWindow
{
    public int Id { get; set; }

    public int ScheduleId { get; set; }

    public DayOfWeek DayOfWeek { get; set; }

    public int StartMinute { get; set; }

    public int EndMinute { get; set; }

    public TimeWindow Window => new(StartMinute, EndMinute);
}

/// <summary>
/// Replaces the weekly windows on a date range (inclusive): closed or own windows.
/// Open exceptions may share dates if their windows do not overlap; their windows then add up.
/// </summary>
public class OpeningHoursException
{
    public const int ReasonMaxLength = 200;

    public int Id { get; set; }

    public int ScheduleId { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public string Reason { get; set; } = "";

    public bool IsClosed { get; set; }

    public List<ExceptionTimeWindow> Windows { get; set; } = [];

    public bool Covers(DateOnly date) => StartDate <= date && date <= EndDate;

    public bool Overlaps(OpeningHoursException other) => StartDate <= other.EndDate && other.StartDate <= EndDate;

    /// <summary>True if both exceptions cannot apply on the same date: dates overlap and one is closed or their windows overlap.</summary>
    public bool ConflictsWith(OpeningHoursException other) =>
        Overlaps(other) && (IsClosed || other.IsClosed || Windows.Any(w => other.Windows.Any(o => w.Window.Overlaps(o.Window))));
}

public class ExceptionTimeWindow
{
    public int Id { get; set; }

    public int ExceptionId { get; set; }

    public int StartMinute { get; set; }

    public int EndMinute { get; set; }

    public TimeWindow Window => new(StartMinute, EndMinute);
}
