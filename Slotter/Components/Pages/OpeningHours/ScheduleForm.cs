using Slotter.OpeningHours;

namespace Slotter.Components.Pages.OpeningHours;

/// <summary>Editable state of the schedule form. Times are TimeSpan for the time pickers; end 00:00 = 24:00.</summary>
public sealed class ScheduleForm
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public int? ParentId { get; set; }

    public DateTime? ValidFrom { get; set; }

    public DateTime? ValidUntil { get; set; }

    public Dictionary<DayOfWeek, DayForm> Days { get; } = OpeningHoursText.Week.ToDictionary(d => d, _ => new DayForm());

    public List<ExceptionForm> Exceptions { get; } = [];

    public static ScheduleForm From(OpeningHoursSchedule s)
    {
        var form = new ScheduleForm
        {
            Id = s.Id,
            Name = s.Name,
            ParentId = s.ParentScheduleId,
            ValidFrom = s.ValidFrom?.ToDateTime(TimeOnly.MinValue),
            ValidUntil = s.ValidUntil?.ToDateTime(TimeOnly.MinValue),
        };

        foreach (var (day, dayForm) in form.Days)
        {
            dayForm.Windows.AddRange(s.WindowsOf(day).OrderBy(w => w.StartMinute).Select(WindowForm.From));
            dayForm.Open = dayForm.Windows.Count > 0;
        }

        form.Exceptions.AddRange(s.Exceptions.OrderBy(x => x.StartDate).Select(ExceptionForm.From));
        return form;
    }

    /// <summary>Builds the domain object. Returns the weekdays with incomplete windows instead if any.</summary>
    public OpeningHoursSchedule ToSchedule(out List<DayOfWeek> incompleteDays)
    {
        incompleteDays = Days.Where(d => d.Value.Open && d.Value.Windows.Any(w => !w.IsComplete)).Select(d => d.Key).ToList();

        return new OpeningHoursSchedule
        {
            Id = Id,
            Name = Name,
            ParentScheduleId = ParentId,
            ValidFrom = ValidFrom is { } f ? DateOnly.FromDateTime(f) : null,
            ValidUntil = ValidUntil is { } u ? DateOnly.FromDateTime(u) : null,
            WeeklyWindows = Days
                .Where(d => d.Value.Open)
                .SelectMany(d => d.Value.Windows.Where(w => w.IsComplete).Select(w => new WeeklyTimeWindow
                {
                    DayOfWeek = d.Key,
                    StartMinute = w.StartMinute,
                    EndMinute = w.EndMinute,
                }))
                .ToList(),
            Exceptions = Exceptions.Select(x => x.ToException()).ToList(),
        };
    }
}

public sealed class DayForm
{
    public bool Open { get; set; }

    public List<WindowForm> Windows { get; } = [];
}

public sealed class WindowForm
{
    public TimeSpan? Start { get; set; }

    public TimeSpan? End { get; set; }

    public bool IsComplete => Start is not null && End is not null;

    public int StartMinute => OpeningHoursText.ToMinute(Start ?? TimeSpan.Zero);

    public int EndMinute => OpeningHoursText.ToEndMinute(End ?? TimeSpan.Zero);

    public static WindowForm From(TimeWindow w) => new()
    {
        Start = OpeningHoursText.FromMinute(w.StartMinute),
        End = OpeningHoursText.FromMinute(w.EndMinute),
    };

    public WindowForm Copy() => new() { Start = Start, End = End };
}

public sealed class ExceptionForm
{
    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public string Reason { get; set; } = "";

    public bool IsClosed { get; set; } = true;

    public List<WindowForm> Windows { get; } = [];

    public static ExceptionForm From(OpeningHoursException x)
    {
        var form = new ExceptionForm
        {
            StartDate = x.StartDate.ToDateTime(TimeOnly.MinValue),
            EndDate = x.EndDate.ToDateTime(TimeOnly.MinValue),
            Reason = x.Reason,
            IsClosed = x.IsClosed,
        };
        form.Windows.AddRange(x.Windows.OrderBy(w => w.StartMinute).Select(w => WindowForm.From(w.Window)));
        return form;
    }

    public ExceptionForm Copy()
    {
        var copy = new ExceptionForm { StartDate = StartDate, EndDate = EndDate, Reason = Reason, IsClosed = IsClosed };
        copy.Windows.AddRange(Windows.Select(w => w.Copy()));
        return copy;
    }

    public OpeningHoursException ToException()
    {
        var start = DateOnly.FromDateTime(StartDate ?? DateTime.MinValue);
        return new OpeningHoursException
        {
            StartDate = start,
            EndDate = EndDate is { } e ? DateOnly.FromDateTime(e) : start,
            Reason = Reason,
            IsClosed = IsClosed,
            Windows = IsClosed
                ? []
                : Windows.Where(w => w.IsComplete)
                    .Select(w => new ExceptionTimeWindow { StartMinute = w.StartMinute, EndMinute = w.EndMinute })
                    .ToList(),
        };
    }

    public string Dates => EndDate is null || EndDate == StartDate
        ? OpeningHoursText.Date(DateOnly.FromDateTime(StartDate ?? DateTime.MinValue))
        : $"{OpeningHoursText.Date(DateOnly.FromDateTime(StartDate ?? DateTime.MinValue))} – {OpeningHoursText.Date(DateOnly.FromDateTime(EndDate.Value))}";
}
