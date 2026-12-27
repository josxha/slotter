using Slotter.BlockedTimes;
using Slotter.Bookings;

namespace Slotter.Tests.BlockedTimes;

public sealed class BlockedTimeConflictsTests
{
    private static readonly DateTime Day = new(2027, 1, 6);

    private static DateTime T(string time) => Day + TimeSpan.Parse(time);

    private static List<BookedInterval> Block(string start, string? end, int? blocked, int instances, int id = 1) =>
        BlockedTimeConflicts.Intervals(id, T(start), end is null ? null : T(end), blocked, instances).ToList();

    [Theory]
    [InlineData(null, 2, 2)]
    [InlineData(1, 2, 1)]
    [InlineData(3, 1, 1)]
    public void Blocked_instances_at_most_all(int? blocked, int instances, int expected) =>
        Assert.Equal(expected, BlockedTimeConflicts.Blocked(blocked, instances));

    [Fact]
    public void Open_end_is_max_value_and_marked()
    {
        var interval = Assert.Single(Block("08:00", null, null, 1, id: 7));
        Assert.Equal((DateTime.MaxValue, 7), (interval.End, interval.BlockedTimeId));
    }

    [Fact]
    public void Full_block_over_booking()
    {
        var result = BlockedTimeConflicts.Find(1, T("08:00"), T("18:00"), Block("08:00", "18:00", null, 1),
            [new BookingSpan(10, T("13:00"), T("14:00"))]);
        Assert.Equal([10], result);
    }

    [Fact]
    public void Partial_block_leaves_a_free_instance()
    {
        var result = BlockedTimeConflicts.Find(2, T("08:00"), T("18:00"), Block("08:00", "18:00", 1, 2),
            [new BookingSpan(10, T("13:00"), T("14:00"))]);
        Assert.Empty(result);
    }

    [Fact]
    public void Two_partial_blocks_take_both_instances()
    {
        var blocked = Block("08:00", "18:00", 1, 2).Concat(Block("08:00", "18:00", 1, 2, id: 2)).ToList();
        var result = BlockedTimeConflicts.Find(2, T("08:00"), T("18:00"), blocked, [new BookingSpan(10, T("13:00"), T("14:00"))]);
        Assert.Equal([10], result);
    }

    [Fact]
    public void Open_end_covers_later_bookings()
    {
        var result = BlockedTimeConflicts.Find(1, T("08:00"), null, Block("08:00", null, null, 1),
            [new BookingSpan(10, Day.AddDays(30), Day.AddDays(30).AddHours(1))]);
        Assert.Equal([10], result);
    }

    [Fact]
    public void Adjacent_booking_does_not_conflict()
    {
        var result = BlockedTimeConflicts.Find(1, T("08:00"), T("13:00"), Block("08:00", "13:00", null, 1),
            [new BookingSpan(10, T("13:00"), T("14:00")), new BookingSpan(11, T("07:00"), T("08:00"))]);
        Assert.Empty(result);
    }

    [Fact]
    public void Two_bookings_with_one_free_instance_both_listed()
    {
        // 3 instances, 1 blocked: two overlapping bookings fit, a third one at the same time exceeds.
        var bookings = new List<BookingSpan>
        {
            new(10, T("13:00"), T("14:00")),
            new(11, T("13:30"), T("15:00")),
            new(12, T("16:00"), T("17:00")),
        };
        Assert.Empty(BlockedTimeConflicts.Find(3, T("08:00"), T("18:00"), Block("08:00", "18:00", 1, 3), bookings));
        Assert.Equal([10, 11], BlockedTimeConflicts.Find(2, T("08:00"), T("18:00"), Block("08:00", "18:00", 1, 2), bookings).Order());
    }

    private static BlockedTime Of(int id, string start, string? end, int? instances, params int[] resourceIds) => new()
    {
        Id = id, Start = T(start), End = end is null ? null : T(end), Instances = instances,
        Resources = resourceIds.Select(r => new BlockedTimeResource { BlockedTimeId = id, ResourceId = r }).ToList(),
    };

    [Fact]
    public void Blocked_member_is_one_instance_of_its_set()
    {
        // Set 1 with members 2 and 3; block 1 blocks member 3, block 2 one instance of the set.
        var intervals = BlockedTimeQueries.Intervals([Of(1, "08:00", "18:00", null, 3), Of(2, "10:00", "12:00", 1, 1)], 1, 2);
        Assert.Equal([(T("10:00"), T("12:00"), (int?)null), (T("08:00"), T("18:00"), 3)],
            intervals.Select(i => (i.Start, i.End, i.MemberId)));
    }

    [Fact]
    public void Member_in_overlapping_blocks_counts_once()
    {
        var intervals = BlockedTimeQueries.Intervals(
            [Of(1, "08:00", "12:00", null, 3), Of(2, "10:00", "14:00", null, 3), Of(3, "09:00", "11:00", null, 3, 2)], 1, 2);
        Assert.Equal([(T("08:00"), T("12:00"), 1, 3), (T("12:00"), T("14:00"), 2, 3), (T("09:00"), T("11:00"), 3, 2)],
            intervals.Select(i => (i.Start, i.End, i.BlockedTimeId!.Value, i.MemberId!.Value)).OrderBy(x => x.Item4 == 2).ToList());
    }

    [Fact]
    public void Block_with_no_instances_blocks_no_member()
    {
        Assert.Empty(BlockedTimeQueries.Intervals([Of(1, "08:00", "18:00", 0, 1, 3)], 1, 2));
        Assert.Empty(BlockedTimeQueries.Intervals([Of(1, "08:00", "18:00", null, 9)], 1, 2, id => id == 3));
    }

    [Fact]
    public void Set_full_when_members_are_blocked()
    {
        var blocked = BlockedTimeQueries.Intervals([Of(1, "08:00", "18:00", null, 2), Of(2, "08:00", "18:00", null, 3)], 1, 2);
        Assert.NotEmpty(BookingConflicts.Check(2, T("13:00"), T("14:00"), blocked));
        Assert.Empty(BookingConflicts.Check(2, T("13:00"), T("14:00"), blocked.Take(1)));
    }
}
