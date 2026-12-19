namespace Slotter.Backups;

/// <summary>Validation and next run time of a <see cref="BackupSchedule"/>; free of database and UI code.</summary>
public static class BackupScheduleRules
{
    public const int MaxKeepLast = 1000;
    public const int MaxAgeDaysLimit = 3650;

    public static BackupProblem? Check(BackupSchedule schedule) => schedule switch
    {
        { Frequency: BackupFrequency.Hourly, IntervalHours: < 1 or > 24 } => BackupProblem.InvalidInterval,
        { KeepLast: < 1 or > MaxKeepLast } => BackupProblem.InvalidKeepLast,
        { MaxAgeDays: < 1 or > MaxAgeDaysLimit } => BackupProblem.InvalidMaxAge,
        { Frequency: not BackupFrequency.Off, Sections.Count: 0 } => BackupProblem.NoSections,
        _ => null,
    };

    /// <summary>
    /// The first scheduled time after <paramref name="afterUtc"/> (UTC), or null when the schedule is off. Times are local wall-clock times in
    /// <paramref name="zone"/>; a local time skipped by a daylight saving change runs at the first valid time after it, a repeated one runs once.
    /// Hourly schedules count whole hours from local midnight (every 6 hours: 00:00, 06:00, 12:00, 18:00).
    /// </summary>
    public static DateTime? NextOccurrence(BackupSchedule schedule, DateTime afterUtc, TimeZoneInfo zone)
    {
        if (schedule.Frequency == BackupFrequency.Off)
        {
            return null;
        }

        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(afterUtc, DateTimeKind.Utc), zone);
        for (var day = local.Date.AddDays(-1); day <= local.Date.AddDays(8); day = day.AddDays(1))
        {
            foreach (var time in TimesOn(schedule, day))
            {
                var utc = ToUtc(day + time, zone);
                if (utc > afterUtc)
                {
                    return utc;
                }
            }
        }

        return null;
    }

    private static IEnumerable<TimeSpan> TimesOn(BackupSchedule schedule, DateTime day) => schedule.Frequency switch
    {
        BackupFrequency.Hourly => Enumerable.Range(0, 24 / schedule.IntervalHours + (24 % schedule.IntervalHours == 0 ? 0 : 1))
            .Select(i => TimeSpan.FromHours(i * schedule.IntervalHours)),
        BackupFrequency.Daily => [schedule.Time.ToTimeSpan()],
        BackupFrequency.Weekly when day.DayOfWeek == schedule.Weekday => [schedule.Time.ToTimeSpan()],
        _ => [],
    };

    private static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        // Ambiguous times (clocks go back) run at their first occurrence: the earlier UTC time has the larger offset.
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
    }
}
