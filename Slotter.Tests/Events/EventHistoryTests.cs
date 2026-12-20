using Slotter.Bookables;
using Slotter.Events;

namespace Slotter.Tests.Events;

public class EventHistoryTests
{
    [Fact]
    public void Resource_lines_order_use_before_block_for_the_same_resource()
    {
        var printer = new Resource { Name = "Prusa MK4" };
        var laser = new Resource { Name = "laser cutter" };

        var lines = EventHistory.ResourceLines([
            new EventResource { Resource = printer, Mode = EventResourceMode.Block, Instances = 1 },
            new EventResource { Resource = laser, Mode = EventResourceMode.Use },
            new EventResource { Resource = printer, Mode = EventResourceMode.Use, Instances = 2 },
        ]);

        Assert.Equal(["use:all:laser cutter", "use:2:Prusa MK4", "block:1:Prusa MK4"], lines);
    }
}
