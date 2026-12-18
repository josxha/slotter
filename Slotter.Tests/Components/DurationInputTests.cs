using Slotter.Components.Shared;
using Slotter.Time;

namespace Slotter.Tests.Components;

public class DurationInputTests
{
    [Fact]
    public void Shows_stored_minutes_in_the_largest_dividing_unit()
    {
        var input = new DurationInput(TimeUnits.All);
        Assert.Equal(TimeUnit.Hours, input.Unit);
        input.Show(1440);
        Assert.Equal((1, TimeUnit.Days), (input.Number, input.Unit));
        input.Show(90);
        Assert.Equal((90, TimeUnit.Minutes), (input.Number, input.Unit));
        input.Show(null);
        Assert.Null(input.Number);
        Assert.Null(input.Minutes);
    }

    [Fact]
    public void Shows_only_the_offered_units()
    {
        var input = new DurationInput([TimeUnit.Minutes]);
        Assert.Equal(TimeUnit.Minutes, input.Unit);
        input.Show(120);
        Assert.Equal((120, TimeUnit.Minutes), (input.Number, input.Unit));
    }

    [Fact]
    public void Units_without_minutes_are_rejected() => Assert.Throws<ArgumentException>(() => new DurationInput([TimeUnit.Hours]));

    [Fact]
    public void Entered_values_return_minutes_and_keep_their_unit()
    {
        var input = new DurationInput(TimeUnits.All);
        input.Show(1440);
        Assert.Equal(2880, input.SetNumber(2));
        Assert.Equal(2, input.SetUnit(TimeUnit.Minutes));
        Assert.Equal(60, input.SetNumber(60));

        // The bound value comes back as a parameter; 60 entered as minutes is not switched to 1 hour.
        input.Show(60);
        Assert.Equal((60, TimeUnit.Minutes), (input.Number, input.Unit));
        Assert.Null(input.SetNumber(null));
    }
}
