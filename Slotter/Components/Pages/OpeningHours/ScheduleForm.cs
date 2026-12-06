using Slotter.OpeningHours;

namespace Slotter.Components.Pages.OpeningHours;

/// <summary>Editable state of the schedule form. Times are TimeSpan for the time pickers; end 00:00 = end of day.</summary>
public sealed class ScheduleForm
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public int? ParentId { get; set; }

    public ScheduleColor? Color { get; set; }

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
            Color = s.Color,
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

    /// <summary>Unsaved form with the parent, colour, validity, windows and exceptions of <paramref name="s"/>, named <paramref name="name"/>.</summary>
    public static ScheduleForm CopyOf(OpeningHoursSchedule s, string name)
    {
        var form = From(s);
        form.Id = 0;
        form.Name = name;
        return form;
    }

    /// <summary>Switches a weekday open (with one empty window) or closed (removes its windows).</summary>
    public void SetOpen(DayOfWeek day, bool open)
    {
        var dayForm = Days[day];
        dayForm.Open = open;
        if (!open)
        {
            dayForm.Windows.Clear();
        }
        else if (dayForm.Windows.Count == 0)
        {
            dayForm.Windows.Add(new WindowForm());
        }
    }

    /// <summary>Copies open state and windows of <paramref name="source"/> to <paramref name="targets"/>.</summary>
    public void CopyTo(DayOfWeek source, IEnumerable<DayOfWeek> targets)
    {
        var from = Days[source];
        foreach (var target in targets.Where(t => t != source))
        {
            var to = Days[target];
            to.Open = from.Open;
            to.Windows.Clear();
            to.Windows.AddRange(from.Windows.Select(w => w.Copy()));
        }
    }

    /// <summary>Errors for windows that lack start or end, on open weekdays and on exceptions with own windows.</summary>
    public List<ScheduleIssue> IncompleteWindows()
    {
        var issues = Days
            .Where(d => d.Value.Open && d.Value.Windows.Any(w => !w.IsComplete))
            .Select(d => new ScheduleIssue(ScheduleIssueCodes.TimeMissing, ScheduleFields.Weekday(d.Key), d.Key))
            .ToList();
        issues.AddRange(Exceptions
            .Select((x, i) => (x, i))
            .Where(e => !e.x.IsClosed && e.x.Windows.Any(w => !w.IsComplete))
            .Select(e => new ScheduleIssue(ScheduleIssueCodes.TimeMissing, ScheduleFields.Exception(e.i), e.x.Reason)));
        return issues;
    }

    /// <summary>Builds the domain object. Incomplete windows are left out; check <see cref="IncompleteWindows"/> first.</summary>
    public OpeningHoursSchedule ToSchedule()
    {
        return new OpeningHoursSchedule
        {
            Id = Id,
            Name = Name,
            ParentScheduleId = ParentId,
            Color = Color,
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

    public int EndMinute => OpeningHoursText.ToEndMinute(End ?? TimeSpan.Zero, Start ?? TimeSpan.Zero);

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

    /// <summary>The dialog requires a reason that is not only whitespace.</summary>
    public bool HasReason => !string.IsNullOrWhiteSpace(Reason);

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
