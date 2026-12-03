using Slotter.OpeningHours;

namespace Slotter.Tests.OpeningHours;

internal static class ScheduleBuilder
{
    private static int _nextId = 1000;

    public static OpeningHoursSchedule Schedule(string name, int? id = null)
    {
        var schedule = new OpeningHoursSchedule { Id = id ?? Interlocked.Increment(ref _nextId), Name = name };
        schedule.NormalizedName = OpeningHoursSchedule.Normalize(name);
        return schedule;
    }

    public static int M(string hhmm)
    {
        var parts = hhmm.Split(':');
        return int.Parse(parts[0]) * 60 + int.Parse(parts[1]);
    }

    public static TimeWindow W(string start, string end) => new(M(start), M(end));

    public static OpeningHoursSchedule Open(this OpeningHoursSchedule s, DayOfWeek day, string start, string end)
    {
        s.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = M(start), EndMinute = M(end) });
        return s;
    }

    public static OpeningHoursSchedule OpenWeekdays(this OpeningHoursSchedule s, DayOfWeek from, DayOfWeek to, string start, string end)
    {
        for (var d = from; d <= to; d++)
        {
            s.Open(d, start, end);
        }

        return s;
    }

    public static OpeningHoursSchedule Closed(this OpeningHoursSchedule s, string reason, DateOnly from, DateOnly? to = null)
    {
        s.Exceptions.Add(new OpeningHoursException { Reason = reason, StartDate = from, EndDate = to ?? from, IsClosed = true });
        return s;
    }

    public static OpeningHoursSchedule Special(this OpeningHoursSchedule s, string reason, DateOnly from, DateOnly to, params (string Start, string End)[] windows)
    {
        s.Exceptions.Add(new OpeningHoursException
        {
            Reason = reason,
            StartDate = from,
            EndDate = to,
            Windows = windows.Select(w => new ExceptionTimeWindow { StartMinute = M(w.Start), EndMinute = M(w.End) }).ToList(),
        });
        return s;
    }

    public static OpeningHoursSchedule WithParent(this OpeningHoursSchedule s, OpeningHoursSchedule parent)
    {
        s.ParentSchedule = parent;
        s.ParentScheduleId = parent.Id;
        return s;
    }

    public static DateOnly D(string iso) => DateOnly.Parse(iso);

    public static DateTime T(string iso) => DateTime.Parse(iso);
}
