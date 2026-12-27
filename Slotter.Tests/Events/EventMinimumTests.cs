using Slotter.Events;

namespace Slotter.Tests.Events;

public sealed class EventMinimumTests
{
    private static readonly DateTime Friday = new(2027, 1, 8, 14, 0, 0);
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    [Theory]
    [InlineData(3, EventLeadUnit.Minutes, "2027-01-08 13:57")]
    [InlineData(2, EventLeadUnit.Hours, "2027-01-08 12:00")]
    [InlineData(2, EventLeadUnit.Days, "2027-01-06 14:00")]
    public void Deadline_is_the_lead_before_the_start(int amount, EventLeadUnit unit, string expected) =>
        Assert.Equal(DateTime.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), EventMinimum.Deadline(Friday, new EventLead(amount, unit), Utc));

    [Theory]
    [InlineData(10, 9)]
    [InlineData(2, 1)]
    [InlineData(null, 998)]
    public void Max_is_one_below_the_places(int? places, int expected) => Assert.Equal(expected, EventMinimum.Max(places));

    [Fact]
    public void Validate_checks_range_and_deadline()
    {
        var lead = new EventLead(2, EventLeadUnit.Days);
        Assert.Empty(EventMinimum.Validate(null, null, 5));
        Assert.Empty(EventMinimum.Validate(4, lead, 5));
        Assert.Empty(EventMinimum.Validate(998, lead, null));

        var tooHigh = Assert.Single(EventMinimum.Validate(5, lead, 5));
        Assert.Equal((EventProblemCode.MinimumOutOfRange, EventFields.Minimum, 4), (tooHigh.Code, tooHigh.Field, tooHigh.Count));
        Assert.Equal(EventProblemCode.MinimumOutOfRange, Assert.Single(EventMinimum.Validate(0, lead, 5)).Code);
        Assert.Equal(EventProblemCode.MinimumOutOfRange, Assert.Single(EventMinimum.Validate(1, lead, 1)).Code);
        Assert.Equal(EventProblemCode.DeadlineRequired, Assert.Single(EventMinimum.Validate(4, null, 5)).Code);
        Assert.Equal(EventProblemCode.DeadlineOutOfRange, Assert.Single(EventMinimum.Validate(4, new EventLead(0, EventLeadUnit.Days), 5)).Code);
        Assert.Equal(EventProblemCode.DeadlineOutOfRange, Assert.Single(EventMinimum.Validate(4, new EventLead(1000, EventLeadUnit.Days), 5)).Code);
        Assert.Equal(EventProblemCode.DeadlineOutOfRange, Assert.Single(EventMinimum.Validate(4, new EventLead(1, (EventLeadUnit)9), 5)).Code);
    }

    [Fact]
    public void IsDue_from_the_deadline_until_the_start()
    {
        var lead = new EventLead(2, EventLeadUnit.Days);
        Assert.False(EventMinimum.IsDue(Friday, 4, lead, Friday.AddDays(-2).AddMinutes(-1), Utc));
        Assert.True(EventMinimum.IsDue(Friday, 4, lead, Friday.AddDays(-2), Utc));
        Assert.True(EventMinimum.IsDue(Friday, 4, lead, Friday.AddMinutes(-1), Utc));
        Assert.False(EventMinimum.IsDue(Friday, 4, lead, Friday, Utc));
        Assert.False(EventMinimum.IsDue(Friday, null, null, Friday.AddDays(-1), Utc));
    }

    [Fact]
    public void DeadlinePassed_only_for_a_set_or_changed_minimum()
    {
        var lead = new EventLead(2, EventLeadUnit.Days);
        var now = Friday.AddDays(-1);
        Assert.True(EventMinimum.DeadlinePassed(Friday, 4, lead, null, null, now, Utc));
        Assert.True(EventMinimum.DeadlinePassed(Friday, 5, lead, 4, lead, now, Utc));
        Assert.True(EventMinimum.DeadlinePassed(Friday, 4, new EventLead(3, EventLeadUnit.Days), 4, lead, now, Utc));
        Assert.False(EventMinimum.DeadlinePassed(Friday, 4, lead, 4, lead, now, Utc));
        Assert.False(EventMinimum.DeadlinePassed(Friday, null, null, 4, lead, now, Utc));
        Assert.False(EventMinimum.DeadlinePassed(Friday, 4, new EventLead(12, EventLeadUnit.Hours), null, null, now, Utc));
    }

    [Fact]
    public void Minutes_and_hours_count_real_time_across_a_daylight_saving_switch()
    {
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        // Clocks jump from 02:00 to 03:00 on 28 March 2027.
        var start = new DateTime(2027, 3, 28, 3, 30, 0);
        Assert.Equal(new DateTime(2027, 3, 28, 0, 30, 0), EventMinimum.Deadline(start, new EventLead(2, EventLeadUnit.Hours), berlin));
        Assert.Equal(new DateTime(2027, 3, 26, 3, 30, 0), EventMinimum.Deadline(start, new EventLead(2, EventLeadUnit.Days), berlin));
        // 2 hours before 03:30 CEST (01:30 UTC) is 23:30 UTC.
        Assert.False(EventMinimum.IsDue(start, 4, new EventLead(2, EventLeadUnit.Hours), new DateTime(2027, 3, 27, 23, 29, 0), berlin));
        Assert.True(EventMinimum.IsDue(start, 4, new EventLead(2, EventLeadUnit.Hours), new DateTime(2027, 3, 27, 23, 30, 0), berlin));
    }
}
