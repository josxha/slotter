using Slotter.Time;

namespace Slotter.Tests.Time;

public class TimeUnitsTests
{
    [Theory]
    [InlineData(1440, 1, TimeUnit.Days)]
    [InlineData(2880, 2, TimeUnit.Days)]
    [InlineData(90, 90, TimeUnit.Minutes)]
    [InlineData(120, 2, TimeUnit.Hours)]
    [InlineData(0, 0, TimeUnit.Minutes)]
    public void Split_uses_the_largest_dividing_unit(int minutes, int value, TimeUnit unit) =>
        Assert.Equal((value, unit), TimeUnits.Split(minutes));

    [Fact]
    public void Split_uses_only_the_given_units()
    {
        Assert.Equal((24, TimeUnit.Hours), TimeUnits.Split(1440, [TimeUnit.Minutes, TimeUnit.Hours]));
        Assert.Equal((90, TimeUnit.Minutes), TimeUnits.Split(90, [TimeUnit.Hours]));
    }

    [Fact]
    public void UpTo_offers_the_units_not_longer_than_the_maximum()
    {
        Assert.Equal([TimeUnit.Minutes], TimeUnits.UpTo(30));
        Assert.Equal([TimeUnit.Minutes, TimeUnit.Hours], TimeUnits.UpTo(240));
        Assert.Equal(TimeUnits.All, TimeUnits.UpTo(1440));
    }

    [Theory]
    [InlineData(1, TimeUnit.Days, 1440)]
    [InlineData(90, TimeUnit.Minutes, 90)]
    [InlineData(2, TimeUnit.Hours, 120)]
    [InlineData(366, TimeUnit.Days, 527_040)]
    public void ToMinutes_converts_back(int value, TimeUnit unit, int minutes) => Assert.Equal(minutes, TimeUnits.ToMinutes(value, unit));

    [Fact]
    public void ToMinutes_caps_overflow() => Assert.Equal(int.MaxValue, TimeUnits.ToMinutes(int.MaxValue, TimeUnit.Days));
}
