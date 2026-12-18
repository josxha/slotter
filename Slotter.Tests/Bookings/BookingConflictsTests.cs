using Slotter.Bookings;

namespace Slotter.Tests.Bookings;

public class BookingConflictsTests
{
    private static readonly DateTime Monday = new(2027, 1, 4);

    private static DateTime At(string time) => Monday + TimeSpan.Parse(time);

    private static BookedInterval B(string start, string end) => new(At(start), At(end));

    [Fact]
    public void Resource_already_booked()
    {
        var conflicts = BookingConflicts.Check(1, At("13:30"), At("14:30"), [B("13:00", "14:00")]);
        Assert.Equal([B("13:00", "14:00")], conflicts);
    }

    [Fact]
    public void Adjacent_booking_does_not_overlap()
    {
        Assert.Empty(BookingConflicts.Check(1, At("14:00"), At("15:00"), [B("13:00", "14:00")]));
        Assert.Empty(BookingConflicts.Check(1, At("12:00"), At("13:00"), [B("13:00", "14:00")]));
    }

    [Fact]
    public void Second_instance_free()
    {
        Assert.Empty(BookingConflicts.Check(2, At("13:00"), At("14:00"), [B("13:00", "14:00")]));
    }

    [Fact]
    public void Instances_full_at_one_moment()
    {
        var conflicts = BookingConflicts.Check(2, At("13:45"), At("14:15"), [B("13:00", "14:00"), B("13:30", "15:00")]);
        Assert.Equal([B("13:00", "14:00"), B("13:30", "15:00")], conflicts);
    }

    [Fact]
    public void Instances_free_at_every_moment()
    {
        Assert.Empty(BookingConflicts.Check(2, At("13:30"), At("14:30"), [B("13:00", "14:00"), B("14:00", "15:00")]));
    }

    [Fact]
    public void Full_moment_after_the_new_start_is_found()
    {
        // At 13:00 one booking is active, at 13:30 two.
        var conflicts = BookingConflicts.Check(2, At("13:00"), At("14:00"), [B("12:00", "13:45"), B("13:30", "15:00"), B("09:00", "10:00")]);
        Assert.Equal([B("12:00", "13:45"), B("13:30", "15:00")], conflicts);
    }

    [Fact]
    public void Counting_interval_adds_the_larger_buffer_once()
    {
        Assert.Equal(B("13:00", "14:30"), BookingConflicts.Counting(At("13:00"), At("14:00"), 0, 30));
        Assert.Equal(B("13:00", "14:30"), BookingConflicts.Counting(At("13:00"), At("14:00"), 30, 30));
        Assert.Equal(B("12:30", "14:30"), BookingConflicts.Counting(At("13:00"), At("14:00"), 60, 30));
        Assert.Equal(B("12:00", "14:00"), BookingConflicts.Counting(At("13:00"), At("14:00"), 60, 0));
    }

    [Fact]
    public void Buffer_after_keeps_the_next_slot_free()
    {
        Assert.Equal([B("13:00", "14:00")], BookingConflicts.CheckBuffers(1, 0, 30, At("14:00"), At("15:00"), [B("13:00", "14:00")]));
        Assert.Empty(BookingConflicts.CheckBuffers(1, 0, 30, At("14:30"), At("15:30"), [B("13:00", "14:00")]));
    }

    [Fact]
    public void Buffer_before_keeps_the_previous_slot_free()
    {
        Assert.Equal([B("13:00", "14:00")], BookingConflicts.CheckBuffers(1, 30, 0, At("12:00"), At("13:00"), [B("13:00", "14:00")]));
        Assert.Empty(BookingConflicts.CheckBuffers(1, 30, 0, At("11:30"), At("12:30"), [B("13:00", "14:00")]));
    }

    [Fact]
    public void Buffers_before_and_after_do_not_add_up()
    {
        // Gap of max(30, 30) = 30 minutes between consecutive bookings, in both orders.
        Assert.Empty(BookingConflicts.CheckBuffers(1, 30, 30, At("14:30"), At("15:30"), [B("13:00", "14:00")]));
        Assert.Empty(BookingConflicts.CheckBuffers(1, 30, 30, At("11:30"), At("12:30"), [B("13:00", "14:00")]));
        Assert.NotEmpty(BookingConflicts.CheckBuffers(1, 30, 30, At("14:00"), At("15:00"), [B("13:00", "14:00")]));
    }

    [Fact]
    public void Buffers_leave_other_instances_free()
    {
        Assert.Empty(BookingConflicts.CheckBuffers(2, 0, 30, At("14:00"), At("15:00"), [B("13:00", "14:00")]));
    }

    [Fact]
    public void Blocked_times_are_not_checked_against_buffers()
    {
        var blocked = B("15:00", "16:00") with { BlockedTimeId = 1 };
        Assert.Empty(BookingConflicts.CheckBuffers(1, 0, 30, At("14:00"), At("15:00"), [blocked]));
    }

    [Fact]
    public void Blocked_instances_take_capacity_in_the_buffer_check()
    {
        // 2 instances, one blocked all day: the other is still in the buffer after 13:00–14:00.
        var blocked = B("08:00", "18:00") with { BlockedTimeId = 1 };
        Assert.Equal([B("13:00", "14:00")], BookingConflicts.CheckBuffers(2, 0, 30, At("14:00"), At("15:00"), [blocked, B("13:00", "14:00")]));
        Assert.Empty(BookingConflicts.CheckBuffers(2, 0, 30, At("14:30"), At("15:30"), [blocked, B("13:00", "14:00")]));
    }

    [Fact]
    public void A_buffer_may_lie_in_a_blocked_time_of_a_free_instance()
    {
        // The new booking's own buffer after reaches 15:00–15:30, where one of two instances is blocked.
        var blocked = B("15:00", "16:00") with { BlockedTimeId = 1 };
        Assert.Empty(BookingConflicts.CheckBuffers(2, 0, 30, At("14:00"), At("15:00"), [blocked, B("12:00", "13:00")]));
    }

    [Fact]
    public void Without_buffers_nothing_is_checked()
    {
        Assert.Empty(BookingConflicts.CheckBuffers(1, 0, 0, At("14:00"), At("15:00"), [B("13:00", "14:00")]));
    }
}
