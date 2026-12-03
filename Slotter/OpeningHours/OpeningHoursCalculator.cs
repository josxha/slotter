namespace Slotter.OpeningHours;

/// <summary>Which rule determined the hours of a day.</summary>
public enum HoursSource
{
    BaseHours,
    SeasonalPeriod,
    Override,
    OutsideValidity,
    /// <summary>Closed because the parent schedule is closed.</summary>
    Parent
}

/// <summary>Effective opening hours of one schedule on one date.</summary>
/// <param name="Windows">Open windows, sorted and merged; empty means closed.</param>
/// <param name="Reason">Override reason, seasonal period name or, for <see cref="HoursSource.Parent"/>, the parent's reason.</param>
/// <param name="LimitedBy">Name of the parent schedule when it closed or shortened the day.</param>
public sealed record DayHours(
    DateOnly Date,
    IReadOnlyList<TimeRange> Windows,
    HoursSource Source,
    string? Reason,
    string? LimitedBy)
{
    public bool IsClosed => Windows.Count == 0;
}

/// <summary>
/// Computes effective opening hours (FR-014): validity, then override, else seasonal period, else base
/// weekly hours; then intersection with the parent's effective hours.
/// </summary>
/// <param name="lookup">Returns a schedule with periods and overrides; must resolve the parent chain.</param>
public sealed class OpeningHoursCalculator(Func<int, Schedule?> lookup)
{
    public OpeningHoursCalculator(IReadOnlyDictionary<int, Schedule> schedules) : this(id => schedules.GetValueOrDefault(id))
    {
    }

    public DayHours GetDay(int scheduleId, DateOnly date) => GetDay(scheduleId, date, []);

    /// <summary>
    /// Whether the schedule is open at <paramref name="instant"/> (FR-014, FR-021). Windows are wall-clock times in
    /// <paramref name="timeZone"/>: on daylight saving changes a skipped hour is never open and a repeated hour is
    /// open twice if its clock time lies in a window.
    /// </summary>
    public bool IsOpen(int scheduleId, DateTimeOffset instant, TimeZoneInfo timeZone)
    {
        var local = TimeZoneInfo.ConvertTime(instant, timeZone).DateTime;
        var minute = local.Hour * 60 + local.Minute;
        return GetDay(scheduleId, DateOnly.FromDateTime(local)).Windows.Any(w => w.Start <= minute && minute < w.End);
    }

    public IReadOnlyList<DayHours> GetRange(int scheduleId, DateOnly from, int days) =>
        Enumerable.Range(0, days).Select(i => GetDay(scheduleId, from.AddDays(i))).ToList();

    /// <summary>Hours of the schedule itself, without the parent limitation.</summary>
    public static DayHours GetOwnDay(Schedule schedule, DateOnly date)
    {
        if ((schedule.ValidFrom is { } from && date < from) || (schedule.ValidTo is { } to && date > to))
        {
            return new DayHours(date, [], HoursSource.OutsideValidity, null, null);
        }

        var dateOverride = schedule.Overrides.FirstOrDefault(o => o.StartDate <= date && date <= o.EndDate);
        if (dateOverride is not null)
        {
            return new DayHours(date, TimeRange.Normalize(dateOverride.Windows.Select(w => w.Range)),
                HoursSource.Override, dateOverride.Reason, null);
        }

        var period = schedule.SeasonalPeriods.FirstOrDefault(p => p.StartDate <= date && date <= p.EndDate);
        if (period is not null)
        {
            return new DayHours(date, WindowsOn(period.WeeklyWindows, date.DayOfWeek),
                HoursSource.SeasonalPeriod, period.Name, null);
        }

        return new DayHours(date, WindowsOn(schedule.WeeklyWindows, date.DayOfWeek), HoursSource.BaseHours, null, null);
    }

    public static List<TimeRange> WindowsOn(IEnumerable<WeeklyWindow> windows, DayOfWeek day) =>
        TimeRange.Normalize(windows.Where(w => w.DayOfWeek == day).Select(w => w.Range));

    private DayHours GetDay(int scheduleId, DateOnly date, HashSet<int> visited)
    {
        var schedule = lookup(scheduleId) ?? throw new KeyNotFoundException($"Schedule {scheduleId} not found.");

        visited.Add(scheduleId);
        var own = GetOwnDay(schedule, date);

        // A missing parent or a cycle (prevented on save, see decision 011) leaves the schedule unlimited.
        if (schedule.ParentId is not { } parentId || visited.Contains(parentId) || lookup(parentId) is not { } parentSchedule)
        {
            return own;
        }

        var parent = GetDay(parentId, date, visited);
        var parentName = parentSchedule.Name;
        if (own.IsClosed)
        {
            return own;
        }

        if (parent.IsClosed)
        {
            return new DayHours(date, [], HoursSource.Parent, parent.Reason, parentName);
        }

        var windows = TimeRange.Intersect(own.Windows, parent.Windows);
        if (windows.Count == 0)
        {
            return new DayHours(date, [], HoursSource.Parent, parent.Reason, parentName);
        }

        var shortened = !windows.SequenceEqual(own.Windows);
        return own with { Windows = windows, LimitedBy = shortened ? parentName : null };
    }
}
