using Slotter.Bookables;

namespace Slotter.Tests.Bookables;

public class DeadlineUnitsTests
{
    [Theory]
    [InlineData(1440, 1, DeadlineUnit.Days)]
    [InlineData(2880, 2, DeadlineUnit.Days)]
    [InlineData(90, 90, DeadlineUnit.Minutes)]
    [InlineData(120, 2, DeadlineUnit.Hours)]
    [InlineData(0, 0, DeadlineUnit.Minutes)]
    public void Split_uses_the_largest_dividing_unit(int minutes, int value, DeadlineUnit unit) =>
        Assert.Equal((value, unit), DeadlineUnits.Split(minutes));

    [Theory]
    [InlineData(1, DeadlineUnit.Days, 1440)]
    [InlineData(90, DeadlineUnit.Minutes, 90)]
    [InlineData(2, DeadlineUnit.Hours, 120)]
    [InlineData(366, DeadlineUnit.Days, 527_040)]
    public void ToMinutes_converts_back(int value, DeadlineUnit unit, int minutes) => Assert.Equal(minutes, DeadlineUnits.ToMinutes(value, unit));

    [Fact]
    public void ToMinutes_caps_overflow() => Assert.Equal(int.MaxValue, DeadlineUnits.ToMinutes(int.MaxValue, DeadlineUnit.Days));
}
