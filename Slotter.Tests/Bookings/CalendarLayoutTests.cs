using Slotter.Bookings;
using Slotter.OpeningHours;

namespace Slotter.Tests.Bookings;

public sealed class CalendarLayoutTests
{
    private static readonly DateTime Monday = new(2027, 1, 4);

    private static DateTime At(string time) => Monday + TimeSpan.Parse(time);

    private static CalendarEntry E(string start, string end, CalendarEntryKind kind = CalendarEntryKind.Booking) => new(At(start), At(end), kind);

    private static TimeWindow W(string start, string end) =>
        new((int)TimeSpan.Parse(start).TotalMinutes, end == "24:00" ? 1440 : (int)TimeSpan.Parse(end).TotalMinutes);

    [Fact]
    public void Overlapping_entries_use_as_few_rows_as_needed()
    {
        var (rows, free) = CalendarLayout.Rows(4, [E("13:00", "14:00"), E("13:30", "15:00")]);

        Assert.Equal(2, rows.Count);
        Assert.True(free);
    }

    [Fact]
    public void Adjacent_entries_share_a_row()
    {
        var (rows, free) = CalendarLayout.Rows(4, [E("14:00", "15:00"), E("13:00", "14:00")]);

        var row = Assert.Single(rows);
        Assert.Equal([At("13:00"), At("14:00")], row.Select(e => e.Start));
        Assert.True(free);
    }

    [Fact]
    public void No_entries_gives_only_the_free_row()
    {
        var (rows, free) = CalendarLayout.Rows(4, []);

        Assert.Empty(rows);
        Assert.True(free);
    }

    [Fact]
    public void All_instances_used_gives_no_free_row()
    {
        var (rows, free) = CalendarLayout.Rows(2, [E("13:00", "14:00"), E("13:00", "14:00")]);

        Assert.Equal(2, rows.Count);
        Assert.False(free); // no free instance left
    }

    [Fact]
    public void Kept_booking_over_a_block_shares_a_row_with_a_blocked_instance()
    {
        var blocked = E("08:00", "18:00", CalendarEntryKind.Blocked);
        var (rows, free) = CalendarLayout.Rows(2, [blocked, blocked, E("13:00", "14:00")]);

        Assert.Equal(2, rows.Count);
        Assert.False(free); // all instances blocked
        Assert.Equal([CalendarEntryKind.Blocked, CalendarEntryKind.Booking], rows[0].Select(e => e.Kind));
    }

    [Fact]
    public void Partial_block_uses_free_rows_before_sharing()
    {
        var blocked = E("08:00", "18:00", CalendarEntryKind.Blocked);
        var (rows, free) = CalendarLayout.Rows(5, [blocked, blocked, blocked, E("13:00", "14:00")]);

        Assert.Equal(4, rows.Count);
        Assert.True(free);
    }

    [Fact]
    public void One_instance_with_kept_booking_over_a_block_has_one_row()
    {
        var (rows, free) = CalendarLayout.Rows(1, [E("13:00", "14:00"), E("08:00", "18:00", CalendarEntryKind.Blocked)]);

        var row = Assert.Single(rows);
        Assert.Equal(2, row.Count);
        Assert.False(free);
    }

    [Fact]
    public void Blocked_bars_spread_over_rows_with_kept_bookings()
    {
        var (rows, free) = CalendarLayout.Rows(2, [
            E("08:00", "18:00", CalendarEntryKind.Blocked), E("08:00", "18:00", CalendarEntryKind.Blocked),
            E("10:00", "11:00"), E("10:00", "11:00")]);

        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Single(r, e => e.Kind == CalendarEntryKind.Blocked));
        Assert.False(free); // all instances blocked
    }

    [Fact]
    public void Block_of_all_instances_has_no_free_row()
    {
        var blocked = new CalendarEntry(At("00:00"), At("23:59"), CalendarEntryKind.Blocked, Blocked: 2, Instances: 2);
        var (rows, free) = CalendarLayout.Rows(2, [blocked, blocked]);

        Assert.Equal(2, rows.Count);
        Assert.False(free);
    }

    [Fact]
    public void Block_of_all_instances_for_some_hours_has_no_free_row()
    {
        var blocked = new CalendarEntry(At("08:00"), At("10:00"), CalendarEntryKind.Blocked, Blocked: 2, Instances: 2);
        var (rows, free) = CalendarLayout.Rows(2, [blocked, blocked, E("12:00", "13:00")]);

        Assert.Equal(2, rows.Count);
        Assert.False(free);
    }

    [Fact]
    public void Two_blocked_times_that_together_block_all_instances_have_no_free_row()
    {
        var first = new CalendarEntry(At("08:00"), At("12:00"), CalendarEntryKind.Blocked, Blocked: 1, Instances: 2);
        var second = new CalendarEntry(At("10:00"), At("14:00"), CalendarEntryKind.Blocked, Blocked: 1, Instances: 2);
        var (rows, free) = CalendarLayout.Rows(2, [first, second]);

        Assert.Equal(2, rows.Count);
        Assert.False(free);
    }

    [Fact]
    public void Blocked_times_one_after_another_keep_the_free_row()
    {
        var first = new CalendarEntry(At("08:00"), At("10:00"), CalendarEntryKind.Blocked, Blocked: 1, Instances: 2);
        var second = new CalendarEntry(At("10:00"), At("12:00"), CalendarEntryKind.Blocked, Blocked: 1, Instances: 2);
        var (rows, free) = CalendarLayout.Rows(2, [first, second]);

        Assert.Single(rows);
        Assert.True(free);
    }

    [Fact]
    public void Block_of_some_instances_keeps_the_free_row()
    {
        var blocked = new CalendarEntry(At("08:00"), At("18:00"), CalendarEntryKind.Blocked, Blocked: 1, Instances: 2);
        var (rows, free) = CalendarLayout.Rows(2, [blocked]);

        Assert.Single(rows);
        Assert.True(free);
    }

    [Fact]
    public void Bookings_alone_may_need_more_rows_than_instances()
    {
        var (rows, free) = CalendarLayout.Rows(1, [E("13:00", "14:00"), E("13:30", "15:00")]);

        Assert.Equal(2, rows.Count);
        Assert.False(free);
    }

    [Fact]
    public void One_instance_has_one_row_and_no_free_row()
    {
        Assert.Equal((1, false), Count(CalendarLayout.Rows(1, [])));
        Assert.Equal((1, false), Count(CalendarLayout.Rows(1, [E("13:00", "14:00")])));

        static (int, bool) Count((List<List<CalendarEntry>> Rows, bool Free) r) => (r.Rows.Count, r.Free);
    }

    [Fact]
    public void Range_cuts_bookings_that_overlap_the_opening_hours()
    {
        Assert.Equal((At("12:00"), At("18:00")), CalendarLayout.Range(Monday, [W("12:00", "18:00")], [(At("17:00"), At("22:00"))]));
        Assert.Equal((At("12:00"), At("18:00")), CalendarLayout.Range(Monday, [W("12:00", "18:00")], [(At("08:00"), At("20:00"))]));
        Assert.Equal((At("08:00"), At("18:00")), CalendarLayout.Range(Monday, [W("12:00", "18:00")], [(At("08:00"), At("12:00"))]));
    }

    [Fact]
    public void Entry_kinds_in_legend_order()
    {
        CalendarResource Resource(params CalendarEntryKind[] kinds) =>
            new(1, "Laser cutter", null, null, 1, 30, 30, true, [kinds.Select(k => E("13:00", "14:00", k)).ToList()], false, [], [], [], []);
        var day = new CalendarDay(Monday, At("12:00"), At("18:00"),
            [Resource(CalendarEntryKind.Blocked, CalendarEntryKind.Booking), Resource(CalendarEntryKind.Event, CalendarEntryKind.Booking)]);

        Assert.Equal([CalendarEntryKind.Booking, CalendarEntryKind.Event, CalendarEntryKind.Blocked], CalendarLayout.EntryKinds([day]));
        Assert.Empty(CalendarLayout.EntryKinds([new CalendarDay(Monday, Monday, Monday, [])]));
    }

    [Fact]
    public void Range_spans_full_hours_of_the_opening_hours_and_bookings()
    {
        Assert.Equal((At("09:00"), At("18:00")), CalendarLayout.Range(Monday, [W("12:00", "18:00"), W("09:30", "16:00")], []));
        Assert.Equal((At("09:00"), At("20:00")),
            CalendarLayout.Range(Monday, [W("12:00", "18:00"), W("09:30", "16:00")], [(At("18:30"), At("19:15"))]));
        Assert.Equal((Monday, Monday.AddDays(1)), CalendarLayout.Range(Monday, [], [(Monday.AddHours(-2), Monday.AddDays(2))]));
        Assert.Equal((Monday, Monday), CalendarLayout.Range(Monday, [], [(Monday.AddDays(-1), Monday)]));
    }

    [Fact]
    public void Closed_periods_are_the_gaps()
    {
        var closed = CalendarLayout.Closed(At("09:00"), At("18:00"), [W("10:00", "12:00"), W("13:00", "16:00")]);

        Assert.Equal([(At("09:00"), At("10:00")), (At("12:00"), At("13:00")), (At("16:00"), At("18:00"))], closed);
        Assert.Equal([(At("09:00"), At("18:00"))], CalendarLayout.Closed(At("09:00"), At("18:00"), []));
    }

    [Fact]
    public void Slots_follow_the_grid_inside_the_range()
    {
        Assert.Equal([At("09:00"), At("09:30"), At("10:00"), At("10:30")], CalendarLayout.Slots(At("09:00"), At("11:00"), 30));
        Assert.Equal([At("10:30"), At("12:00")], CalendarLayout.Slots(At("10:00"), At("14:00"), 90));
    }

    [Fact]
    public void Free_slot_needs_opening_hours_time_and_a_free_instance()
    {
        IReadOnlyList<TimeWindow> open = [W("12:00", "18:00")];
        IReadOnlyList<BookedInterval> booked = [new(At("14:00"), At("15:00"))];
        var now = At("13:10");

        Assert.False(CalendarLayout.IsFree(At("11:30"), 30, 1, open, booked, now)); // closed and ended
        Assert.False(CalendarLayout.IsFree(At("12:30"), 30, 1, open, booked, now)); // ended
        Assert.True(CalendarLayout.IsFree(At("13:00"), 30, 1, open, booked, now)); // running
        Assert.False(CalendarLayout.IsFree(At("14:00"), 30, 1, open, booked, now)); // booked
        Assert.True(CalendarLayout.IsFree(At("14:00"), 30, 2, open, booked, now)); // second instance
        Assert.False(CalendarLayout.IsFree(At("18:00"), 30, 1, open, booked, now)); // closed
    }

    [Fact]
    public void Selection_spans_slots_with_minimum_duration_and_free_slots_only()
    {
        var resource = new CalendarResource(1, "Laser cutter", null, null, 1, 30, 60, true, [], false, [],
            [At("13:00"), At("13:30"), At("14:00"), At("14:30")], [true, true, false, true], []);

        Assert.Equal((At("13:00"), At("14:00")), CalendarLayout.Selection(resource, 0, 0)); // minimum duration
        Assert.Equal((At("13:00"), At("14:00")), CalendarLayout.Selection(resource, 1, 0));
        Assert.Null(CalendarLayout.Selection(resource, 0, 2)); // taken slot in between
        Assert.Null(CalendarLayout.Selection(resource, 0, 9));
        Assert.Null(CalendarLayout.Selection(resource with { CanBook = false }, 0, 0));
        Assert.Null(CalendarLayout.Selection(resource, 1, 1)); // minimum duration reaches the taken slot 14:00
        Assert.Null(CalendarLayout.Selection(resource, 3, 3)); // minimum duration ends after the last slot
        Assert.Equal(2, CalendarLayout.MinSlots(resource));
        Assert.Equal(1, CalendarLayout.MinSlots(resource with { MinDurationMinutes = 0 }));
        Assert.Equal(2, CalendarLayout.MinSlots(resource with { MinDurationMinutes = 45 }));
    }

    [Fact]
    public void Day_slot_needs_the_whole_day_shown_and_open()
    {
        var day = Monday.AddDays(1);
        IReadOnlyList<TimeWindow> allDay = [W("00:00", "24:00")];

        Assert.Equal([Monday], CalendarLayout.Slots(Monday, day, 1440));
        Assert.Empty(CalendarLayout.Slots(At("08:00"), day, 1440));
        Assert.True(CalendarLayout.IsFree(Monday, 1440, 1, allDay, [], At("13:00"))); // running
        Assert.False(CalendarLayout.IsFree(Monday, 1440, 1, [W("08:00", "24:00")], [], At("07:00")));
        Assert.False(CalendarLayout.IsFree(Monday, 1440, 1, allDay, [new(At("13:00"), At("14:00"))], At("07:00")));
        // A buffer of one day after Sunday's loan takes Monday.
        Assert.False(CalendarLayout.IsFree(Monday, 1440, 1, allDay, [new(Monday.AddDays(-1), Monday)], At("07:00"), bufferAfter: 1440));

        var resource = new CalendarResource(1, "Sewing machine", null, null, 1, 1440, 1440, true, [], false, [], [Monday], [true], []);
        Assert.Equal((Monday, day), CalendarLayout.Selection(resource, 0, 0));
        Assert.Null(CalendarLayout.Selection(resource with { MinDurationMinutes = 2880 }, 0, 0)); // two days do not fit one day's grid
    }

    [Fact]
    public void Highlights_are_clipped_to_the_shown_range()
    {
        var windows = new ColoredWindows("Lab", ScheduleColor.Green, [new TimeWindow(8 * 60, 12 * 60), new TimeWindow(19 * 60, 22 * 60)]);

        var highlights = CalendarLayout.Highlights(At("09:00"), At("18:00"), [windows]);

        Assert.Equal([new CalendarHighlight(At("09:00"), At("12:00"), "Lab", ScheduleColor.Green)], highlights);
    }

    [Fact]
    public void Legend_lists_each_coloured_schedule_once_by_name()
    {
        var lab = new CalendarHighlight(At("12:00"), At("18:00"), "Lab", ScheduleColor.Green);
        var staff = new CalendarHighlight(At("08:00"), At("12:00"), "Staff hours", ScheduleColor.Blue);
        var day = new CalendarDay(At("00:00"), At("08:00"), At("18:00"), [Resource(staff, lab), Resource(lab)]);

        Assert.Equal([("Lab", ScheduleColor.Green), ("Staff hours", ScheduleColor.Blue)], CalendarLayout.Legend([day, day]));
    }

    [Fact]
    public void Slot_tooltip_names_the_coloured_schedules_open_at_the_slot()
    {
        var resource = Resource(new CalendarHighlight(At("08:00"), At("12:00"), "Staff hours", ScheduleColor.Blue),
            new CalendarHighlight(At("10:00"), At("18:00"), "Lab", ScheduleColor.Green));

        Assert.Equal("Staff hours", CalendarLayout.SlotSchedules(resource, At("08:00")));
        Assert.Equal("Staff hours, Lab", CalendarLayout.SlotSchedules(resource, At("11:00")));
        Assert.Null(CalendarLayout.SlotSchedules(resource, At("18:00")));
    }

    private static CalendarResource Resource(params CalendarHighlight[] highlights) =>
        new(1, "Laser cutter", null, null, 1, 30, 30, true, [], false, [], [], [], highlights);

    [Fact]
    public void A_buffer_does_not_share_its_row_with_the_next_booking()
    {
        var first = E("13:00", "14:00") with { BufferFrom = At("13:00"), BufferTo = At("14:30") };
        var second = E("14:00", "15:00") with { BufferFrom = At("14:00"), BufferTo = At("15:30") };
        var third = E("14:30", "15:30") with { BufferFrom = At("14:30"), BufferTo = At("16:00") };

        var rows = CalendarLayout.Assign([first, second, third]);

        Assert.Equal([[first, third], [second]], rows);
    }
}
