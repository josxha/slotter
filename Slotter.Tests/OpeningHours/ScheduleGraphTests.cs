using Slotter.OpeningHours;
using static Slotter.Tests.OpeningHours.ScheduleBuilder;

namespace Slotter.Tests.OpeningHours;

public class ScheduleGraphTests
{
    private static (OpeningHoursSchedule Campus, OpeningHoursSchedule Building, OpeningHoursSchedule Lab, OpeningHoursSchedule Other) Graph()
    {
        var campus = Schedule("Campus", 1);
        var building = Schedule("Building", 2);
        building.ParentScheduleId = 1;
        var lab = Schedule("Lab", 3);
        lab.ParentScheduleId = 2;
        var other = Schedule("Other", 4);
        return (campus, building, lab, other);
    }

    [Fact]
    public void Descendants_are_direct_and_indirect_children()
    {
        var (campus, building, lab, other) = Graph();
        Assert.Equal([2, 3], ScheduleGraph.Descendants([campus, building, lab, other], 1).Order());
        Assert.Empty(ScheduleGraph.Descendants([campus, building, lab, other], 3));
    }

    [Fact]
    public void Parent_candidates_exclude_self_and_descendants()
    {
        var (campus, building, lab, other) = Graph();
        Assert.Equal(["Campus", "Other"], ScheduleGraph.ParentCandidates([campus, building, lab, other], 2).Select(s => s.Name));
        Assert.Equal(4, ScheduleGraph.ParentCandidates([campus, building, lab, other], 0).Count);
    }

    [Fact]
    public void Descendants_terminate_on_existing_cycle()
    {
        var a = Schedule("A", 1);
        var b = Schedule("B", 2);
        a.ParentScheduleId = 2;
        b.ParentScheduleId = 1;
        Assert.Equal([2], ScheduleGraph.Descendants([a, b], 1));
    }
}
