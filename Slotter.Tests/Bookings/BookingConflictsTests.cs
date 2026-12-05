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
}
