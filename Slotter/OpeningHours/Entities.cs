namespace Slotter.OpeningHours;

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

    public List<WeeklyTimeWindow> WeeklyWindows { get; set; } = [];

    public List<OpeningHoursException> Exceptions { get; set; } = [];

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public bool IsValidOn(DateOnly date) =>
        (ValidFrom is null || date >= ValidFrom) && (ValidUntil is null || date <= ValidUntil);

    public IEnumerable<TimeWindow> WindowsOf(DayOfWeek day) =>
        WeeklyWindows.Where(w => w.DayOfWeek == day).Select(w => w.Window);

    public OpeningHoursException? ExceptionOn(DateOnly date) =>
        Exceptions.FirstOrDefault(e => e.Covers(date));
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

/// <summary>Replaces the weekly windows on a date range (inclusive): closed or own windows.</summary>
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
}

public class ExceptionTimeWindow
{
    public int Id { get; set; }

    public int ExceptionId { get; set; }

    public int StartMinute { get; set; }

    public int EndMinute { get; set; }

    public TimeWindow Window => new(StartMinute, EndMinute);
}
