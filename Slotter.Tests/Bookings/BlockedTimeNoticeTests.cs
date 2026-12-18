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

    private static BlockedTimeNotice Notice(DateTime? end) => new("Laser cutter", Monday.AddHours(8), end, "Maintenance", 1, 1);
}
