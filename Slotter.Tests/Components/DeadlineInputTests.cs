using Slotter.Bookables;
using Slotter.Components.Pages.Bookables;

namespace Slotter.Tests.Components;

public class DeadlineInputTests
{
    [Fact]
    public void Shows_stored_minutes_in_the_largest_dividing_unit()
    {
        var input = new DeadlineInput();
        input.Show(1440);
        Assert.Equal((1, DeadlineUnit.Days), (input.Number, input.Unit));
        input.Show(90);
        Assert.Equal((90, DeadlineUnit.Minutes), (input.Number, input.Unit));
        input.Show(null);
        Assert.Null(input.Number);
        Assert.Null(input.Minutes);
    }

    [Fact]
    public void Entered_values_return_minutes_and_keep_their_unit()
    {
        var input = new DeadlineInput();
        input.Show(1440);
        Assert.Equal(2880, input.SetNumber(2));
        Assert.Equal(2, input.SetUnit(DeadlineUnit.Minutes));
        Assert.Equal(60, input.SetNumber(60));

        // The bound value comes back as a parameter; 60 entered as minutes is not switched to 1 hour.
        input.Show(60);
        Assert.Equal((60, DeadlineUnit.Minutes), (input.Number, input.Unit));
        Assert.Null(input.SetNumber(null));
    }
}
