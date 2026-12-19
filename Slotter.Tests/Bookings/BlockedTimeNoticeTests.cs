using Slotter.Bookings;

namespace Slotter.Tests.Bookings;

public sealed class BlockedTimeNoticeTests
{
    private static readonly DateTime Monday = new(2030, 1, 14);

    [Theory]
    [InlineData(13, 14, true)]
    [InlineData(7, 8, false)]
    [InlineData(7, 9, true)]
    [InlineData(18, 19, false)]
    [InlineData(17, 19, true)]
    public void Overlaps_the_selected_interval(int start, int end, bool expected) =>
        Assert.Equal(expected, Notice(Monday.AddHours(18)).Overlaps(Monday.AddHours(start), Monday.AddHours(end)));

    [Fact]
    public void Open_end_overlaps_every_later_interval()
    {
        Assert.True(Notice(null).Overlaps(Monday.AddDays(30), Monday.AddDays(31)));
        Assert.False(Notice(null).Overlaps(Monday, Monday.AddHours(8)));
    }

    [Theory]
    [InlineData(1, 13, true)]
    [InlineData(2, 13, false)]
    [InlineData(1, 7, false)]
    public void Conflicts_only_for_the_resource_of_the_booking(int resourceId, int start, bool expected) =>
        Assert.Equal(expected, Notice(Monday.AddHours(18)).ConflictsWith(resourceId, Monday.AddHours(start), Monday.AddHours(start + 1)));

    private static BlockedTimeNotice Notice(DateTime? end) => new(1, "Laser cutter", Monday.AddHours(8), end, "Maintenance");
}
