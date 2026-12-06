using Slotter.OpeningHours;
using static Slotter.Tests.OpeningHours.ScheduleBuilder;

namespace Slotter.Tests.OpeningHours;

public class TimeWindowTests
{
    [Fact]
    public void Touching_windows_do_not_overlap()
    {
        Assert.False(W("09:00", "12:00").Overlaps(W("12:00", "14:00")));
        Assert.True(W("09:00", "12:00").Overlaps(W("11:30", "14:00")));
    }

    [Fact]
    public void Normalize_merges_adjacent_and_overlapping_windows()
    {
        var result = TimeWindow.Normalize([W("12:00", "14:00"), W("09:00", "12:00"), W("15:00", "16:00"), W("15:30", "17:00")]);
        Assert.Equal([W("09:00", "14:00"), W("15:00", "17:00")], result);
    }

    [Fact]
    public void Intersect_splits_by_gaps()
    {
        var result = TimeWindow.Intersect([W("10:00", "15:00")], [W("07:00", "12:00"), W("13:00", "20:00")]);
        Assert.Equal([W("10:00", "12:00"), W("13:00", "15:00")], result);
    }

    [Fact]
    public void Except_returns_uncovered_parts()
    {
        var result = TimeWindow.Except([W("12:30", "18:30")], [W("07:00", "18:00")]);
        Assert.Equal([W("18:00", "18:30")], result);
    }

    [Fact]
    public void Window_until_midnight_is_valid()
    {
        Assert.True(new TimeWindow(M("18:00"), 1440).IsValid);
        Assert.Equal("18:00–00:00", new TimeWindow(M("18:00"), 1440).ToString());
    }
}
