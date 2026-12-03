using Slotter.OpeningHours;

namespace Slotter.Tests;

public class TimeRangeTests
{
    [Theory]
    [InlineData("00:00", 0)]
    [InlineData("12:30", 750)]
    [InlineData("24:00", 1440)]
    public void TryParseTime_Valid(string text, int expected)
    {
        Assert.True(TimeRange.TryParseTime(text, out var minute));
        Assert.Equal(expected, minute);
    }

    [Theory]
    [InlineData("")]
    [InlineData("24:05")]
    [InlineData("12:60")]
    [InlineData("1230")]
    [InlineData("-1:00")]
    public void TryParseTime_Invalid(string text) => Assert.False(TimeRange.TryParseTime(text, out _));

    [Fact]
    public void Subtract_ReturnsUncoveredParts()
    {
        var result = TimeRange.Subtract([new TimeRange(600, 1260)], [new TimeRange(420, 720), new TimeRange(780, 1200)]);

        Assert.Equal([new TimeRange(720, 780), new TimeRange(1200, 1260)], result);
    }

    [Fact]
    public void TouchingRanges_DoNotOverlap() =>
        Assert.False(new TimeRange(750, 795).Overlaps(new TimeRange(795, 840)));
}
