using Slotter.DataCleanup;

namespace Slotter.Tests.DataCleanup;

public sealed class DataCleanupRulesTests
{
    private static readonly DateOnly Today = new(2029, 1, 8);

    [Fact]
    public void Default_cutoff_is_one_year_before_today() => Assert.Equal(new DateOnly(2028, 1, 8), DataCleanupRules.DefaultCutoff(Today));

    [Theory]
    [InlineData(DataCleanupSection.Bookings, DataCleanupMode.Anonymize, 0, null)]
    [InlineData(DataCleanupSection.Bookings, DataCleanupMode.Delete, 0, null)]
    [InlineData(DataCleanupSection.Accounts, DataCleanupMode.Anonymize, -365, null)]
    [InlineData(DataCleanupSection.Accounts, DataCleanupMode.Anonymize, -30, null)]
    [InlineData(DataCleanupSection.Accounts, DataCleanupMode.Delete, -29, DataCleanupProblem.CutoffTooRecent)]
    [InlineData(DataCleanupSection.Events, DataCleanupMode.Delete, 1, DataCleanupProblem.CutoffInFuture)]
    [InlineData(DataCleanupSection.BlockedTimes, DataCleanupMode.Anonymize, 0, DataCleanupProblem.ModeNotSupported)]
    [InlineData(DataCleanupSection.EventLog, DataCleanupMode.Anonymize, 0, DataCleanupProblem.ModeNotSupported)]
    [InlineData(DataCleanupSection.EventLog, DataCleanupMode.Delete, 0, null)]
    [InlineData(DataCleanupSection.MaterialSales, DataCleanupMode.Anonymize, 0, null)]
    public void Check(DataCleanupSection section, DataCleanupMode mode, int days, DataCleanupProblem? expected) =>
        Assert.Equal(expected, DataCleanupRules.Check(new DataCleanupRequest(section, mode, Today.AddDays(days)), Today));

    [Fact]
    public void Cutoff_is_the_local_start_of_the_day()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        Assert.Equal(new DateTime(2028, 7, 1), DataCleanupRules.LocalStart(new DateOnly(2028, 7, 1)));
        Assert.Equal(new DateTime(2028, 6, 30, 22, 0, 0), DataCleanupRules.UtcStart(new DateOnly(2028, 7, 1), zone));
    }

    [Fact]
    public void Cutoff_on_a_day_without_midnight_starts_at_the_first_valid_time()
    {
        // Daylight saving time in Chile starts at midnight, so that day has no 00:00.
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Santiago");
        var day = Enumerable.Range(0, 366).Select(d => new DateOnly(2028, 1, 1).AddDays(d))
            .First(d => zone.IsInvalidTime(d.ToDateTime(TimeOnly.MinValue)));

        var utc = DataCleanupRules.UtcStart(day, zone);

        Assert.Equal(day.ToDateTime(new TimeOnly(1, 0)), TimeZoneInfo.ConvertTimeFromUtc(utc, zone));
    }
}
