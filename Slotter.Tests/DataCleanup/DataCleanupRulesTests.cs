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
    [InlineData(DataCleanupSection.Events, DataCleanupMode.Delete, 1, DataCleanupProblem.CutoffInFuture)]
    [InlineData(DataCleanupSection.BlockedTimes, DataCleanupMode.Anonymize, 0, DataCleanupProblem.ModeNotSupported)]
    [InlineData(DataCleanupSection.EventLog, DataCleanupMode.Anonymize, 0, DataCleanupProblem.ModeNotSupported)]
    [InlineData(DataCleanupSection.EventLog, DataCleanupMode.Delete, 0, null)]
    public void Check(DataCleanupSection section, DataCleanupMode mode, int days, DataCleanupProblem? expected) =>
        Assert.Equal(expected, DataCleanupRules.Check(new DataCleanupRequest(section, mode, Today.AddDays(days)), Today));

    [Fact]
    public void Cutoff_is_the_local_start_of_the_day()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        Assert.Equal(new DateTime(2028, 7, 1), DataCleanupRules.LocalStart(new DateOnly(2028, 7, 1)));
        Assert.Equal(new DateTime(2028, 6, 30, 22, 0, 0), DataCleanupRules.UtcStart(new DateOnly(2028, 7, 1), zone));
    }
}
