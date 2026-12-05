using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.OpeningHours;
using Slotter.Tests.OpeningHours;

namespace Slotter.Tests.Bookings;

public sealed class BookingSlotsTests
{
    private static readonly DateTime Monday = new(2027, 1, 4);
    private static readonly DateTime EarlyMonday = Monday.AddHours(8);

    private static readonly OpeningHoursSchedule Lab =
        ScheduleBuilder.Schedule("Lab").OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "12:00", "18:00");

    private static DateTime At(string time) => Monday + TimeSpan.Parse(time);

    private static SlotResource Slot(string name, int slot = 30, int instances = 1, EndRule rule = EndRule.WithinOpeningHours,
        int? minDuration = null, params (string Start, string End)[] booked) =>
        new(new Resource { Name = name, SlotMinutes = slot, Instances = instances, EndRule = rule, MinDurationMinutes = minDuration },
            [Lab], booked.Select(b => new BookedInterval(At(b.Start), At(b.End))).ToList());

    private static List<string> Starts(int duration, DateTime now, params SlotResource[] resources) =>
        BookingSlots.FreeStarts(Monday, duration, resources.Select(r => new SlotItem([r])).ToList(), now).Select(s => s.ToString("HH:mm")).ToList();

    [Fact]
    public void Start_times_around_a_booking() =>
        Assert.Equal(["12:00", "12:30", "13:00", "15:00", "15:30", "16:00", "16:30", "17:00"],
            Starts(60, EarlyMonday, Slot("Laser cutter", booked: ("14:00", "15:00"))));

    [Fact]
    public void Fully_booked_day_has_no_start() =>
        Assert.Empty(Starts(60, EarlyMonday, Slot("Laser cutter", booked: ("12:00", "18:00"))));

    [Fact]
    public void Second_instance_keeps_times_free() =>
        Assert.Equal(11, Starts(60, EarlyMonday, Slot("Laser cutter", instances: 2, booked: ("12:00", "18:00"))).Count);

    [Fact]
    public void End_may_exceed_closing() =>
        Assert.Contains("17:30", Starts(120, EarlyMonday, Slot("Prusa MK4", rule: EndRule.EndMayExceed)));

    [Fact]
    public void Running_slot_is_offered_ended_slot_is_not() =>
        Assert.Equal(["13:30", "14:00"], Starts(60, At("13:40"), Slot("Laser cutter")).Take(2).ToList());

    [Fact]
    public void Several_resources_use_the_common_grid_and_all_must_be_free() =>
        Assert.Equal(["12:00", "15:00", "16:00", "17:00"],
            Starts(60, EarlyMonday, Slot("Laser cutter", slot: 15, booked: ("13:00", "14:00")), Slot("Prusa MK4", slot: 60, booked: ("14:00", "15:00"))));

    [Fact]
    public void Duration_off_the_grid_or_below_the_minimum_has_no_start()
    {
        Assert.Empty(Starts(45, EarlyMonday, Slot("Laser cutter")));
        Assert.Empty(Starts(60, EarlyMonday, Slot("Laser cutter", minDuration: 90)));
        Assert.Equal(90, BookingSlots.MinDuration([[new Resource { SlotMinutes = 30, MinDurationMinutes = 75 }]]));
    }

    [Fact]
    public void Closed_day_has_no_start() =>
        Assert.Empty(BookingSlots.FreeStarts(Monday.AddDays(5), 60, [new SlotItem([Slot("Laser cutter")])], EarlyMonday));

    private static List<string> AnyStarts(int duration, params SlotItem[] items) =>
        BookingSlots.FreeStarts(Monday, duration, items, EarlyMonday).Select(s => s.ToString("HH:mm")).ToList();

    [Fact]
    public void Any_of_two_printers_is_free_while_one_is_booked()
    {
        var mk4 = Slot("Prusa MK4", booked: ("14:00", "15:00"));
        var xl = Slot("Prusa XL");

        Assert.DoesNotContain("14:00", AnyStarts(60, new SlotItem([mk4])));
        Assert.Contains("14:00", AnyStarts(60, new SlotItem([mk4, xl])));
        Assert.Equal(["Prusa XL"], BookingSlots.FreeCandidates(new SlotItem([mk4, xl]), At("14:00"), At("15:00"), EarlyMonday).Select(r => r.Name));
    }

    [Fact]
    public void Any_combined_with_a_single_resource_needs_both()
    {
        var any = new SlotItem([Slot("Prusa MK4", booked: ("14:00", "15:00")), Slot("Prusa XL")]);
        var laser = new SlotItem([Slot("Laser cutter", booked: ("15:00", "16:00"))]);

        var starts = AnyStarts(60, any, laser);

        Assert.Contains("14:00", starts);
        Assert.DoesNotContain("15:00", starts);
        Assert.Empty(AnyStarts(60, any, new SlotItem([])));
    }

    [Fact]
    public void Candidate_with_a_longer_minimum_is_not_free_for_shorter_durations()
    {
        var item = new SlotItem([Slot("Prusa MK4", minDuration: 120), Slot("Prusa XL", booked: ("12:00", "18:00"))]);

        Assert.Equal(30, BookingSlots.MinDuration([item.Candidates.Select(c => c.Resource).ToList()]));
        Assert.Empty(AnyStarts(60, item));
        Assert.Contains("12:00", AnyStarts(120, item));
    }
}
