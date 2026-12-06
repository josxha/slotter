namespace Slotter.OpeningHours;

/// <summary>Effective opening hours of one date.</summary>
/// <param name="Windows">Open windows, ordered, adjacent windows merged. Empty = closed.</param>
/// <param name="ExceptionReason">Reasons (comma-separated) of the exceptions that apply to this schedule or one of its parents, if any.</param>
public sealed record DayOpeningHours(DateOnly Date, IReadOnlyList<TimeWindow> Windows, string? ExceptionReason)
{
    public bool IsClosed => Windows.Count == 0;
}

/// <summary>
/// Calculates effective opening hours: validity, then exception or weekly windows, then intersection with the parent.
/// Expects <see cref="OpeningHoursSchedule.ParentSchedule"/> to be loaded along the whole chain.
/// All values are local wall-clock dates and times of the installation time zone.
/// </summary>
public static class OpeningHoursCalculator
{
    public static DayOpeningHours GetDay(OpeningHoursSchedule schedule, DateOnly date) =>
        GetDay(schedule, date, []);

    private static DayOpeningHours GetDay(OpeningHoursSchedule schedule, DateOnly date, HashSet<OpeningHoursSchedule> visited)
    {
        if (!visited.Add(schedule))
        {
            throw new InvalidOperationException($"Cyclic parent chain at schedule '{schedule.Name}'.");
        }

        List<TimeWindow> own;
        string? reason = null;

        var valid = schedule.IsValidOn(date);
        if (!valid)
        {
            own = [];
        }
        else if (schedule.ExceptionsOn(date) is { Count: > 0 } exceptions)
        {
            reason = string.Join(", ", exceptions.Select(e => e.Reason).Distinct());
            own = exceptions.Any(e => e.IsClosed) ? [] : TimeWindow.Normalize(exceptions.SelectMany(e => e.Windows).Select(w => w.Window));
        }
        else
        {
            own = TimeWindow.Normalize(schedule.WindowsOf(date.DayOfWeek));
        }

        if (schedule.ParentSchedule is { } parent)
        {
            var parentDay = GetDay(parent, date, visited);
            own = TimeWindow.Intersect(own, parentDay.Windows);
            if (valid)
            {
                // The parent's reason explains a closure only while this schedule itself is valid.
                reason ??= parentDay.ExceptionReason;
            }
        }

        return new DayOpeningHours(date, own, reason);
    }

    /// <summary>
    /// True if [<paramref name="start"/>, <paramref name="end"/>) lies completely within the effective opening hours.
    /// The interval may span several days; seconds are rounded outwards to whole minutes.
    /// </summary>
    public static bool IsWithinOpeningHours(OpeningHoursSchedule schedule, DateTime start, DateTime end)
    {
        if (end <= start)
        {
            return false;
        }

        var startMinute = (int)Math.Floor(start.TimeOfDay.TotalMinutes);
        var endDate = DateOnly.FromDateTime(end);
        var endMinute = (int)Math.Ceiling(end.TimeOfDay.TotalMinutes);
        if (endMinute == 0)
        {
            // Interval ends exactly at midnight: it ends at 24:00 of the previous day.
            endDate = endDate.AddDays(-1);
            endMinute = TimeWindow.MinutesPerDay;
        }

        for (var date = DateOnly.FromDateTime(start); date <= endDate; date = date.AddDays(1))
        {
            var from = date == DateOnly.FromDateTime(start) ? startMinute : 0;
            var to = date == endDate ? endMinute : TimeWindow.MinutesPerDay;
            var day = GetDay(schedule, date);
            if (!day.Windows.Any(w => w.Contains(from, to)))
            {
                return false;
            }
        }

        return true;
    }
}
