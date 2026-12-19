using Slotter.Backups;

namespace Slotter.Tests.Backups;

public sealed class BackupScheduleRulesTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    private static DateTime Utc(int month, int day, int hour, int minute = 0) => new(2030, month, day, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void Off_has_no_next_run() => Assert.Null(BackupScheduleRules.NextOccurrence(new BackupSchedule(), Utc(1, 14, 8), Berlin));

    [Fact]
    public void Daily_runs_at_the_local_time()
    {
        var schedule = new BackupSchedule { Frequency = BackupFrequency.Daily, Time = new TimeOnly(3, 0) };
        Assert.Equal(Utc(1, 15, 2), BackupScheduleRules.NextOccurrence(schedule, Utc(1, 14, 8), Berlin));
        Assert.Equal(Utc(1, 15, 2), BackupScheduleRules.NextOccurrence(schedule, Utc(1, 15, 1, 59), Berlin));
        Assert.Equal(Utc(1, 16, 2), BackupScheduleRules.NextOccurrence(schedule, Utc(1, 15, 2), Berlin));
    }

    [Fact]
    public void Weekly_runs_on_the_weekday()
    {
        // 2030-01-14 is a Monday.
        var schedule = new BackupSchedule { Frequency = BackupFrequency.Weekly, Weekday = DayOfWeek.Sunday, Time = new TimeOnly(2, 0) };
        Assert.Equal(Utc(1, 20, 1), BackupScheduleRules.NextOccurrence(schedule, Utc(1, 14, 8), Berlin));
    }

    [Fact]
    public void Hourly_counts_from_midnight()
    {
        var schedule = new BackupSchedule { Frequency = BackupFrequency.Hourly, IntervalHours = 6 };
        // 09:00 local → 12:00 local = 11:00 UTC.
        Assert.Equal(Utc(1, 14, 11), BackupScheduleRules.NextOccurrence(schedule, Utc(1, 14, 8), Berlin));
        schedule.IntervalHours = 5;
        // 20:00 local is the last run of a day, then 00:00.
        Assert.Equal(Utc(1, 14, 23), BackupScheduleRules.NextOccurrence(schedule, Utc(1, 14, 19, 30), Berlin));
    }

    [Fact]
    public void Daylight_saving_changes()
    {
        // 2030-03-31 02:30 does not exist in Berlin: the backup runs at 03:00 CEST (01:00 UTC).
        var skipped = new BackupSchedule { Frequency = BackupFrequency.Daily, Time = new TimeOnly(2, 30) };
        Assert.Equal(Utc(3, 31, 1), BackupScheduleRules.NextOccurrence(skipped, Utc(3, 30, 12), Berlin));
        // 2030-10-27 02:30 occurs twice: it runs once, at the first occurrence (00:30 UTC).
        Assert.Equal(Utc(10, 27, 0, 30), BackupScheduleRules.NextOccurrence(skipped, Utc(10, 26, 12), Berlin));
        Assert.Equal(Utc(10, 28, 1, 30), BackupScheduleRules.NextOccurrence(skipped, Utc(10, 27, 0, 30), Berlin));
    }

    [Theory]
    [InlineData(BackupFrequency.Hourly, 0, 14, null, BackupProblem.InvalidInterval)]
    [InlineData(BackupFrequency.Hourly, 25, 14, null, BackupProblem.InvalidInterval)]
    [InlineData(BackupFrequency.Daily, 0, 0, null, BackupProblem.InvalidKeepLast)]
    [InlineData(BackupFrequency.Daily, 0, 14, 0, BackupProblem.InvalidMaxAge)]
    [InlineData(BackupFrequency.Daily, 0, 14, 30, null)]
    public void Check(BackupFrequency frequency, int hours, int keep, int? maxAge, BackupProblem? expected) =>
        Assert.Equal(expected, BackupScheduleRules.Check(new BackupSchedule { Frequency = frequency, IntervalHours = hours, KeepLast = keep, MaxAgeDays = maxAge }));

    [Fact]
    public void No_sections() =>
        Assert.Equal(BackupProblem.NoSections, BackupScheduleRules.Check(new BackupSchedule { Frequency = BackupFrequency.Daily, Sections = [] }));
}
