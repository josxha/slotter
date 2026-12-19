using Slotter.Components.Shared;
using Slotter.Time;

namespace Slotter.Tests.Components;

public class DurationInputTests
{
    [Fact]
    public void Shows_stored_minutes_in_the_largest_dividing_unit()
    {
        var input = new DurationInput();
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
    public void Empty_field_uses_the_empty_unit_until_a_unit_is_set()
    {
        var input = new DurationInput();
        input.Show(null, TimeUnit.Minutes);
        Assert.Equal(TimeUnit.Minutes, input.Unit);
        input.Show(null, TimeUnit.Days);
        Assert.Equal(TimeUnit.Days, input.Unit);
        Assert.Equal(45 * 1440, input.SetNumber(45));

        // After a number was entered, the unit no longer follows the empty unit.
        input.SetNumber(null);
        input.Show(null, TimeUnit.Minutes);
        Assert.Equal(TimeUnit.Days, input.Unit);
    }

    [Fact]
    public void Picked_unit_stays_on_an_empty_field()
    {
        var input = new DurationInput();
        input.SetUnit(TimeUnit.Minutes);
        input.Show(null, TimeUnit.Days);
        Assert.Equal(TimeUnit.Minutes, input.Unit);
    }

    [Fact]
    public void Cleared_field_stays_empty_while_bound_to_the_empty_value()
    {
        var input = new DurationInput();
        input.Show(120, emptyValue: 0);
        Assert.Equal(0, input.SetNumber(null) ?? 0);
        input.Show(0, emptyValue: 0);
        Assert.Equal((null, TimeUnit.Hours), (input.Number, input.Unit));

        // A stored 0 that was not cleared by the user is shown.
        var fresh = new DurationInput();
        fresh.Show(0, emptyValue: 0);
        Assert.Equal((0, TimeUnit.Minutes), (fresh.Number, fresh.Unit));

        // A new value from outside replaces the empty field.
        input.Show(30, emptyValue: 0);
        Assert.Equal((30, TimeUnit.Minutes), (input.Number, input.Unit));
    }

    [Fact]
    public void Entered_values_return_minutes_and_keep_their_unit()
    {
        var input = new DurationInput();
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
