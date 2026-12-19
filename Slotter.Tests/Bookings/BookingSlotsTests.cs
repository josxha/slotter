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

    private static List<string> Starts(int duration, DateTime now, SlotResource resource) =>
        BookingSlots.FreeStarts(Monday, duration, new SlotItem([resource]), now).Select(s => s.ToString("HH:mm")).ToList();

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
    public void Duration_off_the_grid_or_below_the_minimum_has_no_start()
    {
        Assert.Empty(Starts(45, EarlyMonday, Slot("Laser cutter")));
        Assert.Empty(Starts(60, EarlyMonday, Slot("Laser cutter", minDuration: 90)));
        Assert.Equal(90, BookingSlots.MinDuration([new Resource { SlotMinutes = 30, MinDurationMinutes = 75 }]));
    }

    [Fact]
    public void Closed_day_has_no_start() =>
        Assert.Empty(BookingSlots.FreeStarts(Monday.AddDays(5), 60, new SlotItem([Slot("Laser cutter")]), EarlyMonday));

    private static List<string> AnyStarts(int duration, SlotItem item) =>
        BookingSlots.FreeStarts(Monday, duration, item, EarlyMonday).Select(s => s.ToString("HH:mm")).ToList();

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
    public void Any_uses_the_common_grid_and_no_candidate_gives_no_start()
    {
        var any = new SlotItem([Slot("Prusa MK4", slot: 15), Slot("Prusa XL", slot: 60)]);

        Assert.Equal(60, BookingSlots.Grid(any.Candidates.Select(c => c.Resource)));
        Assert.Equal(["12:00", "13:00"], AnyStarts(60, any).Take(2).ToList());
        Assert.Empty(AnyStarts(60, new SlotItem([])));
    }

    [Fact]
    public void Any_needs_the_shortest_minimum_of_its_resources()
    {
        var item = new SlotItem([Slot("Prusa MK4", minDuration: 120), Slot("Prusa XL", minDuration: 30)]);

        Assert.Equal(30, BookingSlots.MinDuration(item.Candidates.Select(c => c.Resource).ToList()));
        // 60 minutes fit only the XL, which has the shorter minimum.
        Assert.Contains("12:00", AnyStarts(60, item));
        Assert.Equal(["Prusa XL"], BookingSlots.FreeCandidates(item, At("12:00"), At("13:00"), At("09:00")).Select(r => r.Name));
    }

    private static readonly OpeningHoursSchedule AllDay =
        ScheduleBuilder.Schedule("All day").OpenWeekdays(DayOfWeek.Sunday, DayOfWeek.Saturday, "00:00", "24:00");

    private static SlotResource DaySlot(int? minDuration = null, int bufferAfter = 0, params (DateTime Start, DateTime End)[] booked) =>
        new(new Resource { Name = "Sewing machine", SlotMinutes = 1440, MinDurationMinutes = minDuration, BufferAfterMinutes = bufferAfter },
            [AllDay], booked.Select(b => new BookedInterval(b.Start, b.End)).ToList());

    [Fact]
    public void Day_slot_starts_at_midnight_and_lasts_whole_days()
    {
        Assert.Equal(["00:00"], Starts(1440, EarlyMonday, DaySlot()));
        Assert.Equal(["00:00"], Starts(2880, EarlyMonday, DaySlot()));
        Assert.Empty(Starts(720, EarlyMonday, DaySlot()));
        Assert.Empty(Starts(1440, EarlyMonday, DaySlot(minDuration: 2880)));
        // Running day is offered, an ended one is not.
        Assert.Empty(BookingSlots.FreeStarts(Monday.AddDays(-1), 1440, new SlotItem([DaySlot()]), EarlyMonday));
    }

    [Fact]
    public void Day_slot_is_taken_by_a_booking_or_its_buffer_on_that_day()
    {
        Assert.Empty(Starts(1440, EarlyMonday, DaySlot(booked: (At("20:00"), At("21:00")))));
        Assert.Empty(Starts(2880, EarlyMonday, DaySlot(booked: (Monday.AddDays(1), Monday.AddDays(2)))));
        Assert.Empty(Starts(1440, EarlyMonday, DaySlot(bufferAfter: 1440, booked: (Monday.AddDays(-1), Monday))));
        Assert.Equal(["00:00"], Starts(1440, EarlyMonday, DaySlot(booked: (Monday.AddDays(-1), Monday))));
    }

    [Fact]
    public void Day_slot_does_not_fit_shorter_opening_hours()
    {
        var resource = new SlotResource(new Resource { Name = "Sewing machine", SlotMinutes = 1440 }, [Lab], []);
        Assert.Empty(Starts(1440, EarlyMonday, resource));
    }

    [Fact]
    public void Group_with_a_day_slot_uses_the_day_grid()
    {
        var any = new SlotItem([Slot("Laser cutter"), DaySlot()]);

        Assert.Equal(1440, BookingSlots.Grid(any.Candidates.Select(c => c.Resource)));
        Assert.Equal(1440, BookingSlots.MinDuration(any.Candidates.Select(c => c.Resource).ToList()));
        Assert.Equal(["00:00"], AnyStarts(1440, any));
        Assert.Equal(["Sewing machine"], BookingSlots.FreeCandidates(any, Monday, Monday.AddDays(1), EarlyMonday).Select(r => r.Name));
    }

    private static readonly ResourceOptionValue Lending =
        new() { Id = 32, OptionId = 30, Name = "Lending", SlotMinutes = 1440, EndRule = EndRule.EndInLaterOpening };

    [Fact]
    public void Lending_starts_at_every_start_time_of_the_resource_whose_end_lies_in_an_open_window()
    {
        // Ending at 12:00, when the lab opens, is not in an open window (see "Booking end relative to opening hours").
        var sewing = Slot("Sewing machine", slot: 60);
        Assert.Equal(["13:00", "14:00", "15:00", "16:00", "17:00"],
            BookingSlots.FreeStarts(Monday, 1440, new SlotItem([sewing], Lending), EarlyMonday).Select(s => s.ToString("HH:mm")));
    }

    [Fact]
    public void Without_the_value_a_day_does_not_fit_the_opening_hours() =>
        Assert.Empty(Starts(1440, EarlyMonday, Slot("Sewing machine", slot: 60)));

    [Fact]
    public void Lending_takes_whole_days_only()
    {
        var sewing = Slot("Sewing machine", slot: 60);
        Assert.Empty(BookingSlots.FreeStarts(Monday, 1500, new SlotItem([sewing], Lending), EarlyMonday));
        Assert.Equal(1440, BookingSlots.Step([sewing.Resource], Lending));
        Assert.Equal(1440, BookingSlots.MinDuration([sewing.Resource], ruleValue: Lending));
        Assert.Equal(60, BookingSlots.Step([sewing.Resource]));
    }

    [Fact]
    public void Lending_respects_bookings_on_later_days()
    {
        var sewing = new SlotResource(new Resource { Name = "Sewing machine", SlotMinutes = 60 }, [Lab],
            [new BookedInterval(Monday.AddDays(1).AddHours(15), Monday.AddDays(1).AddHours(16))]);
        Assert.Equal(["13:00", "14:00", "15:00"], BookingSlots.FreeStarts(Monday, 1440, new SlotItem([sewing], Lending), EarlyMonday).Select(s => s.ToString("HH:mm")));
    }
}
