namespace Slotter.OpeningHours;

/// <summary>Editor model of a schedule. Times are text "HH:mm" so invalid input can be reported.</summary>
public sealed class ScheduleInput
{
    public int? Id { get; set; }
    public int Version { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public DateOnly? ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
    public int? ParentId { get; set; }
    public WeekInput Week { get; set; } = new();
    public List<SeasonalPeriodInput> SeasonalPeriods { get; set; } = [];
    public List<DateOverrideInput> Overrides { get; set; } = [];

    public static ScheduleInput From(Schedule s) => new()
    {
        Id = s.Id,
        Version = s.Version,
        Name = s.Name,
        Description = s.Description,
        ValidFrom = s.ValidFrom,
        ValidTo = s.ValidTo,
        ParentId = s.ParentId,
        Week = WeekInput.From(s.WeeklyWindows),
        SeasonalPeriods = s.SeasonalPeriods.OrderBy(p => p.StartDate).Select(p => new SeasonalPeriodInput
        {
            Name = p.Name,
            StartDate = p.StartDate,
            EndDate = p.EndDate,
            Week = WeekInput.From(p.WeeklyWindows)
        }).ToList(),
        Overrides = s.Overrides.OrderBy(o => o.StartDate).Select(o => new DateOverrideInput
        {
            StartDate = o.StartDate,
            EndDate = o.EndDate,
            Reason = o.Reason,
            Closed = o.Windows.Count == 0,
            Windows = o.Windows.OrderBy(w => w.StartMinute).Select(w => WindowInput.From(w.Range)).ToList()
        }).ToList()
    };
}

/// <summary>Seven days, Monday first.</summary>
public sealed class WeekInput
{
    public static readonly DayOfWeek[] Order =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    ];

    public List<DayInput> Days { get; set; } = Order.Select(d => new DayInput { Day = d }).ToList();

    public static WeekInput From(IEnumerable<WeeklyWindow> windows)
    {
        var week = new WeekInput();
        foreach (var day in week.Days)
        {
            day.Windows = windows.Where(w => w.DayOfWeek == day.Day).OrderBy(w => w.StartMinute)
                .Select(w => WindowInput.From(w.Range)).ToList();
            day.Open = day.Windows.Count > 0;
        }

        return week;
    }
}

public sealed class DayInput
{
    public DayOfWeek Day { get; set; }

    /// <summary>When false, the day is closed and its windows are discarded on save.</summary>
    public bool Open { get; set; }

    public List<WindowInput> Windows { get; set; } = [];
}

public sealed class WindowInput
{
    public string Start { get; set; } = "";
    public string End { get; set; } = "";

    public static WindowInput From(TimeRange r) => new() { Start = TimeRange.Format(r.Start), End = TimeRange.Format(r.End) };

    public bool TryGetRange(out TimeRange range)
    {
        range = default;
        if (!TimeRange.TryParseTime(Start, out var start) || !TimeRange.TryParseTime(End, out var end))
        {
            return false;
        }

        range = new TimeRange(start, end);
        return true;
    }
}

public sealed class SeasonalPeriodInput
{
    public string Name { get; set; } = "";
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public WeekInput Week { get; set; } = new();
}

public sealed class DateOverrideInput
{
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Reason { get; set; }
    public bool Closed { get; set; } = true;
    public List<WindowInput> Windows { get; set; } = [];
}
