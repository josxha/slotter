using Slotter.Tests.Bookables;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.BlockedTimes;
using Slotter.Bookings;
using Slotter.Events;
using Slotter.OpeningHours;
using Slotter.Tests.OpeningHours;

namespace Slotter.Tests.Bookings;

/// <summary>Clock: Monday 09:00; "Lab" open Monday–Friday 12:00–18:00 (see <see cref="BookingTestBase"/>).</summary>
public sealed class BookingCalendarServiceTests : BookingTestBase
{
    private readonly BookingCalendarService _calendar;

    public BookingCalendarServiceTests() => _calendar = Scope.ServiceProvider.GetRequiredService<BookingCalendarService>();

    private Task<CalendarDay> DayAsync(Slotter.Data.ApplicationUser user, DateTime date, params int[] groups) =>
        _calendar.GetDayAsync(P(user), date, groups);

    private async Task<int> GroupAsync(string name) =>
        (await Scope.ServiceProvider.GetRequiredService<ResourceGroupService>().SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = Lab, Name = name })).Id!.Value;

    [Fact]
    public async Task Rows_sorted_by_group_then_name_and_filtered_by_group()
    {
        await InitAsync();
        var printing = await GroupAsync("3D printing");
        var laserGroup = await GroupAsync("Laser");
        await CreateResourceAsync("Zeta");
        await CreateResourceAsync("Prusa MK4", r => r.GroupId = printing);
        await CreateResourceAsync("Laser cutter", r => r.GroupId = laserGroup);
        await CreateResourceAsync("Bambu X1", r => r.GroupId = printing);

        var all = await DayAsync(Jdoe, Monday);
        var laser = await DayAsync(Jdoe, Monday, laserGroup);

        // "Zeta" is in group "General".
        Assert.Equal(["Bambu X1", "Prusa MK4", "Zeta", "Laser cutter"], all.Resources.Select(r => r.Name));
        Assert.Equal(["Laser cutter"], laser.Resources.Select(r => r.Name));
        Assert.Equal(["3D printing", TestGroups.Name, "Laser"], (await _calendar.GetGroupsAsync()).Select(g => g.Name));
    }

    [Fact]
    public async Task Resource_filter_adds_single_resources_to_the_groups()
    {
        await InitAsync();
        var printing = await GroupAsync("3D printing");
        var laserGroup = await GroupAsync("Laser");
        var mk4 = await CreateResourceAsync("Prusa MK4", r => r.GroupId = printing);
        var xl = await CreateResourceAsync("Prusa XL", r => r.GroupId = printing);
        await CreateResourceAsync("Laser cutter", r => r.GroupId = laserGroup);

        var single = await _calendar.GetDayAsync(P(Jdoe), Monday, [], [xl]);
        var both = await _calendar.GetDayAsync(P(Jdoe), Monday, [laserGroup], [xl]);
        var week = await _calendar.GetWeekAsync(P(Jdoe), Monday, DayOfWeek.Monday, [], [mk4]);

        Assert.Equal(["Prusa XL"], single.Resources.Select(r => r.Name));
        Assert.Equal(["Prusa XL", "Laser cutter"], both.Resources.Select(r => r.Name));
        Assert.All(week, d => Assert.Equal(["Prusa MK4"], d.Resources.Select(r => r.Name)));
        Assert.Equal(["Laser cutter", "Prusa MK4", "Prusa XL"], (await _calendar.GetResourcesAsync()).Select(r => r.Name));
    }

    [Fact]
    public async Task Range_cuts_bookings_beyond_closing_and_extends_to_bookings_outside()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.EndRule = EndRule.EndMayExceed);
        await BookAsync(Jdoe, At(Monday, "17:00"), At(Monday, "22:00"), laser);
        // Outside the opening hours (e.g. kept after the hours changed): stored directly, the rules would reject it.
        await using (var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<Slotter.Data.ApplicationDbContext>>()
                         .CreateDbContextAsync())
        {
            db.Bookings.Add(new Booking
            {
                UserId = Anna.Id, Start = At(Monday.AddDays(1), "19:00"), End = At(Monday.AddDays(1), "20:00"),
                ResourceId = laser, ResourceName = "Laser cutter",
            });
            await db.SaveChangesAsync();
        }

        var monday = await DayAsync(Jdoe, Monday);
        var tuesday = await DayAsync(Jdoe, Monday.AddDays(1));

        Assert.Equal((At(Monday, "12:00"), At(Monday, "18:00")), (monday.From, monday.To));
        var entry = Assert.Single(Assert.Single(monday.Resources).Rows.SelectMany(r => r));
        Assert.Equal((At(Monday, "17:00"), At(Monday, "18:00")), (entry.Start, entry.End));
        Assert.Equal((At(Monday, "17:00"), At(Monday, "22:00")), (entry.LabelStart, entry.LabelEnd));
        Assert.Equal("k0", entry.Key); // a key of the response, not the booking id
        Assert.Equal((At(Monday.AddDays(1), "12:00"), At(Monday.AddDays(1), "20:00")), (tuesday.From, tuesday.To));
    }

    [Fact]
    public async Task Range_closed_periods_and_closed_day()
    {
        await InitAsync();
        var morning = new OpeningHoursSchedule { Name = "Morning" }.OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "09:30", "16:00");
        var morningId = (await Scope.ServiceProvider.GetRequiredService<OpeningHoursService>().SaveAsync(Admin, morning)).Id!.Value;
        await CreateResourceAsync("Laser cutter");
        await CreateResourceAsync("Prusa MK4", r => r.DefaultScheduleId = morningId);

        var day = await DayAsync(Jdoe, Monday);
        var sunday = await DayAsync(Jdoe, Monday.AddDays(-1));

        Assert.Equal((At(Monday, "09:00"), At(Monday, "18:00")), (day.From, day.To));
        Assert.Equal([(At(Monday, "09:00"), At(Monday, "12:00"))], day.Resources.Single(r => r.Name == "Laser cutter").Closed);
        Assert.True(sunday.IsEmpty);
    }

    [Fact]
    public async Task Day_slot_resource_shows_one_slot_per_day()
    {
        await InitAsync();
        var allDay = new OpeningHoursSchedule { Name = "All day" }.OpenWeekdays(DayOfWeek.Sunday, DayOfWeek.Saturday, "00:00", "24:00");
        var allDayId = (await Scope.ServiceProvider.GetRequiredService<OpeningHoursService>().SaveAsync(Admin, allDay)).Id!.Value;
        var sewing = await CreateResourceAsync("Sewing machine", r => (r.SlotMinutes, r.DefaultScheduleId) = (1440, allDayId));
        await CreateResourceAsync("Laser cutter");
        await BookAsync(Jdoe, Monday.AddDays(1), Monday.AddDays(2), sewing);

        var monday = await DayAsync(Jdoe, Monday);
        var tuesday = await DayAsync(Jdoe, Monday.AddDays(1));

        Assert.Equal((Monday, Monday.AddDays(1)), (monday.From, monday.To));
        var row = monday.Resources.Single(r => r.Name == "Sewing machine");
        Assert.Equal([Monday], row.Slots);
        Assert.Equal([true], row.FreeSlots);
        Assert.Equal((Monday, Monday.AddDays(1)), CalendarLayout.Selection(row, 0, 0));
        Assert.Equal(48, monday.Resources.Single(r => r.Name == "Laser cutter").Slots.Count);
        Assert.Equal([false], tuesday.Resources.Single(r => r.Name == "Sewing machine").FreeSlots);
    }

    [Fact]
    public async Task Coloured_schedules_are_highlighted_for_every_viewer()
    {
        await InitAsync();
        var openingHours = Scope.ServiceProvider.GetRequiredService<OpeningHoursService>();
        var staff = new OpeningHoursSchedule { Name = "Staff hours", Color = ScheduleColor.Blue }
            .OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "08:00", "20:00");
        var staffId = (await openingHours.SaveAsync(Admin, staff)).Id!.Value;
        var lab = (await openingHours.GetAsync(Lab))!;
        lab.Color = ScheduleColor.Green;
        Assert.True((await openingHours.SaveAsync(Admin, lab)).Succeeded);
        await CreateResourceAsync("Laser cutter", r => r.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = StaffRole, ScheduleId = staffId }));
        await CreateResourceAsync("Prusa MK4", r => r.DefaultScheduleId = staffId);
        var building = new OpeningHoursSchedule { Name = "Building" }.OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "08:00", "20:00");
        var buildingId = (await openingHours.SaveAsync(Admin, building)).Id!.Value;
        await CreateResourceAsync("Drill press", r => r.DefaultScheduleId = buildingId);

        var day = await DayAsync(Jdoe, Monday);

        Assert.Empty(day.Resources.Single(r => r.Name == "Drill press").Highlights);

        var laser = day.Resources.Single(r => r.Name == "Laser cutter");
        Assert.Equal([("Lab", ScheduleColor.Green, At(Monday, "12:00"), At(Monday, "18:00")),
                ("Staff hours", ScheduleColor.Blue, At(Monday, "08:00"), At(Monday, "20:00"))],
            laser.Highlights.Select(h => (h.Schedule, h.Color, h.Start, h.End)).OrderBy(h => h.Schedule));
        Assert.Equal(ScheduleColor.Green, (await openingHours.GetAsync(Lab))!.Color);
    }

    [Fact]
    public async Task Compact_rows_free_row_and_partial_block()
    {
        await InitAsync();
        var ls = await CreateResourceAsync("LS200", r => r.Instances = 4);
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = 2);
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), ls);
        await BookAsync(Anna, At(Monday, "13:30"), At(Monday, "15:00"), ls);
        var blocked = await Scope.ServiceProvider.GetRequiredService<BlockedTimeService>().SaveAsync(Admin, null, null,
            new BlockedTimeInput([printer], At(Monday, "08:00"), At(Monday, "18:00"), 1, "Maintenance"));
        Assert.True(blocked.Succeeded);

        var day = await DayAsync(Jdoe, Monday);

        var lsRow = day.Resources.Single(r => r.Id == ls);
        Assert.Equal((2, true), (lsRow.Rows.Count, lsRow.FreeRow));
        var printerRow = day.Resources.Single(r => r.Id == printer);
        var entry = Assert.Single(Assert.Single(printerRow.Rows));
        Assert.Equal((CalendarEntryKind.Blocked, "Maintenance", 1, 2), (entry.Kind, entry.Reason, entry.Blocked, entry.Instances));
        Assert.Equal((At(Monday, "12:00"), At(Monday, "18:00")), (entry.Start, entry.End)); // clipped to the shown range
        Assert.Equal((At(Monday, "08:00"), At(Monday, "18:00")), (entry.LabelStart, entry.LabelEnd)); // label keeps the real period
        Assert.True(printerRow.FreeRow);
    }

    [Fact]
    public async Task Blocks_carry_their_id_only_for_block_managers()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("3D printer");
        var blocked = await Scope.ServiceProvider.GetRequiredService<BlockedTimeService>().SaveAsync(Admin, null, null,
            new BlockedTimeInput([laser], At(Monday, "08:00"), At(Monday, "18:00"), null, "Out of order"));
        var ev = await Scope.ServiceProvider.GetRequiredService<EventService>().SaveAsync(Admin, null, null,
            new EventInput("Workshop", null, At(Monday, "13:00"), At(Monday, "14:00"), null, null, Ben.Id,
                [new(printer, EventResourceMode.Block, null)]), null);
        Assert.True(blocked.Succeeded && ev.Succeeded);
        var managers = (await F.Roles(Scope).SaveAsync(Admin, null, "Block managers", [Permissions.ManageBlockedTimes])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, managers, Anna.Id)).Succeeded);

        async Task<(int? Block, int? EventBlock)> IdsAsync(Slotter.Data.ApplicationUser viewer)
        {
            var day = await DayAsync(viewer, Monday);
            return (day.Resources.Single(r => r.Id == laser).Rows.Single().Single().BlockId,
                day.Resources.Single(r => r.Id == printer).Rows.Single().Single().BlockId);
        }

        Assert.Equal((blocked.Id, (int?)null), await IdsAsync(Anna));
        Assert.Equal(((int?)null, (int?)null), await IdsAsync(Jdoe));
    }

    [Fact]
    public async Task Cancelled_bookings_are_not_shown()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        Assert.True((await Bookings.CancelAsync(Admin, id)).Succeeded);

        var day = await DayAsync(Jdoe, Monday);

        Assert.Empty(Assert.Single(day.Resources.Single().Rows));
    }

    [Fact]
    public async Task Other_bookings_without_details_own_bookings_with_id()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Instances = 2);
        var annas = await BookAsync(Anna, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var own = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var entries = (await DayAsync(Jdoe, Monday)).Resources.Single().Rows.SelectMany(r => r).ToList();

        var other = entries.Single(e => e.Kind == CalendarEntryKind.Booking);
        Assert.Equal((null, null), (other.BookingId, other.UserName));
        var mine = entries.Single(e => e.Kind == CalendarEntryKind.OwnBooking);
        Assert.Equal((own, (string?)null), (mine.BookingId, mine.UserName));
        Assert.NotEqual(annas, own);
    }

    [Fact]
    public async Task Events_show_their_name_and_link_only_with_manage_events()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("3D printer");
        var organizers = (await F.Roles(Scope).SaveAsync(Admin, null, "Organizers", [Permissions.ManageEvents])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, organizers, Anna.Id)).Succeeded);
        var result = await Scope.ServiceProvider.GetRequiredService<EventService>().SaveAsync(Admin, null, null,
            new EventInput("Laser cutter introduction", null, At(Monday, "13:00"), At(Monday, "14:00"), null, null, Ben.Id,
                [new(laser, EventResourceMode.Use, null), new(printer, EventResourceMode.Block, null)]), null);
        Assert.True(result.Succeeded);
        var eventId = result.Id!.Value;

        async Task<(CalendarEntry Used, CalendarEntry Blocked)> EntriesAsync(Slotter.Data.ApplicationUser viewer)
        {
            var day = await DayAsync(viewer, Monday);
            return (day.Resources.Single(r => r.Id == laser).Rows.Single().Single(), day.Resources.Single(r => r.Id == printer).Rows.Single().Single());
        }

        // Without permissions: name, no user, no link.
        var (used, blocked) = await EntriesAsync(Jdoe);
        Assert.Equal(("Laser cutter introduction", (string?)null, (int?)null, (int?)null), (used.EventName, used.UserName, used.BookingId, used.EventId));
        Assert.Equal((CalendarEntryKind.Blocked, "Laser cutter introduction", (int?)null), (blocked.Kind, blocked.EventName, blocked.EventId));
        Assert.Equal((CalendarEntryKind.Event, "k0", "k0"), (used.Kind, used.Key, blocked.Key)); // same event, no id

        // The responsible user without "Manage events" opens the event; the booking is not theirs.
        (used, _) = await EntriesAsync(Ben);
        Assert.Equal((CalendarEntryKind.Event, "Laser cutter introduction", (int?)eventId, (int?)null), (used.Kind, used.EventName, used.EventId, used.BookingId));

        // "View bookings" without "Manage events": the event name, no user name, the booking opens.
        (used, blocked) = await EntriesAsync(Assistant);
        Assert.NotNull(used.BookingId);
        Assert.Equal(((string?)null, (int?)null, (int?)null), (used.UserName, used.EventId, blocked.EventId));

        // "Manage events" (organizer and administrator): both entries link to the event.
        foreach (var viewer in new[] { Anna, AdminUser })
        {
            (used, blocked) = await EntriesAsync(viewer);
            Assert.Equal(((int?)eventId, (int?)eventId, (string?)null), (used.EventId, blocked.EventId, used.UserName));
        }
    }

    [Fact]
    public async Task Viewers_and_administrators_see_names_and_ids()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var annas = await BookAsync(Anna, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var own = await BookAsync(Assistant, At(Monday, "15:00"), At(Monday, "16:00"), laser);

        foreach (var viewer in new[] { Assistant, AdminUser })
        {
            var entries = (await DayAsync(viewer, Monday)).Resources.Single().Rows.Single();
            Assert.Equal((CalendarEntryKind.Booking, (int?)annas, "Anna Berg"), (entries[0].Kind, entries[0].BookingId, entries[0].UserName));
        }

        // Viewers also see the name on their own bookings, which keep their own kind (colour).
        var mine = (await DayAsync(Assistant, Monday)).Resources.Single().Rows.Single()[1];
        Assert.Equal((CalendarEntryKind.OwnBooking, (int?)own), (mine.Kind, mine.BookingId));
        Assert.False(string.IsNullOrEmpty(mine.UserName));
    }

    [Fact]
    public async Task Free_slots_only_for_bookable_resources()
    {
        await InitAsync();
        F.Time.SetLocal(At(Monday, "13:10"));
        var laserRole = (await F.Roles(Scope).SaveAsync(Admin, null, "Laser", [])).Id!;
        var printer = await CreateResourceAsync("Prusa MK4");
        var laser = await CreateResourceAsync("Laser cutter", r =>
        {
            r.BookableByAll = false;
            r.OwnAccessRoles.Add(new ResourceRole { RoleId = laserRole });
        });
        await BookAsync(Anna, At(Monday, "14:00"), At(Monday, "15:00"), printer);

        var day = await DayAsync(Jdoe, Monday);

        var p = day.Resources.Single(r => r.Id == printer);
        Assert.True(p.CanBook);
        var free = p.Slots.Zip(p.FreeSlots).Where(x => x.Second).Select(x => x.First.ToString("HH:mm")).ToList();
        Assert.Equal(["13:00", "13:30", "15:00", "15:30", "16:00", "16:30", "17:00", "17:30"], free);
        var l = day.Resources.Single(r => r.Id == laser);
        Assert.Equal((false, 0), (l.CanBook, l.Slots.Count));
    }

    [Fact]
    public async Task Week_shows_days_open_for_any_role_with_common_hours()
    {
        await InitAsync();
        var hours = Scope.ServiceProvider.GetRequiredService<OpeningHoursService>();
        var saturday = new OpeningHoursSchedule { Name = "Saturday" }.OpenWeekdays(DayOfWeek.Saturday, DayOfWeek.Saturday, "10:00", "14:00");
        var saturdayId = (await hours.SaveAsync(Admin, saturday)).Id!.Value;
        await CreateResourceAsync("Laser cutter",
            r => r.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = StaffRole, ScheduleId = saturdayId }));

        var week = await _calendar.GetWeekAsync(P(Jdoe), Monday.AddDays(2), DayOfWeek.Monday, []);

        Assert.Equal(Enumerable.Range(0, 6).Select(i => Monday.AddDays(i)), week.Select(d => d.Date)); // no Sunday
        Assert.All(week, d => Assert.Equal((d.Date.AddHours(10), d.Date.AddHours(18)), (d.From, d.To)));
        var sat = week[5].Resources.Single();
        Assert.Equal([(week[5].From, week[5].To)], sat.Closed); // open only for "Staff"
        Assert.DoesNotContain(true, sat.FreeSlots);
        Assert.Equal([(At(Monday, "10:00"), At(Monday, "12:00"))], week[0].Resources.Single().Closed);
        Assert.Equal(Monday.AddDays(-1), BookingCalendarService.WeekStart(Monday.AddDays(2), DayOfWeek.Sunday));
        Assert.Empty(await _calendar.GetWeekAsync(P(Jdoe), Monday.AddDays(2), DayOfWeek.Monday, [await GroupAsync("Empty")]));
    }

    [Fact]
    public async Task Next_open_day_skips_closed_days()
    {
        await InitAsync();
        await CreateResourceAsync("Laser cutter");
        var friday = Monday.AddDays(4);

        Assert.Equal(Monday.AddDays(7), await _calendar.NextOpenDayAsync(friday, 1, []));
        Assert.Equal(Monday.AddDays(1), await _calendar.NextOpenDayAsync(Monday, 1, []));
        Assert.Equal(friday.AddDays(-7), await _calendar.NextOpenDayAsync(Monday, -1, []));
        Assert.Null(await _calendar.NextOpenDayAsync(Monday, 1, [await GroupAsync("Empty")]));
        Assert.Null(await _calendar.NextOpenDayAsync(friday, 1, [], maxDays: 2));

        // A booking on a closed day (e.g. kept from earlier opening hours) makes the day shown.
        var factory = Scope.ServiceProvider.GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<Slotter.Data.ApplicationDbContext>>();
        await using (var db = await factory.CreateDbContextAsync())
        {
            var resource = db.Resources.Single();
            db.Bookings.Add(new Booking
            {
                UserId = Jdoe.Id, Start = At(friday.AddDays(1), "10:00"), End = At(friday.AddDays(1), "11:00"),
                ResourceId = resource.Id, ResourceName = resource.Name,
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(friday.AddDays(1), await _calendar.NextOpenDayAsync(friday, 1, []));
        Assert.Equal(friday.AddDays(1), await _calendar.NextOpenDayAsync(Monday.AddDays(7), -1, []));
    }

    [Fact]
    public async Task Changes_that_affect_the_calendar_are_reported_after_commit()
    {
        await InitAsync();
        var resource = await CreateResourceAsync("Laser cutter");
        var reported = new List<IReadOnlySet<Type>>();
        var changes = Scope.ServiceProvider.GetRequiredService<Slotter.Data.DataChanges>();
        changes.Committed += reported.Add;

        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), resource);

        Assert.Contains(reported, t => t.Contains(typeof(Booking)) && BookingCalendarService.Affects(t));
        Assert.False(BookingCalendarService.Affects(new HashSet<Type> { typeof(Slotter.EventLog.EventLogEntry) }));
        Assert.False(BookingCalendarService.Affects(new HashSet<Type> { typeof(Slotter.Data.ApplicationUser) }));
        Assert.True(BookingCalendarService.Affects(new HashSet<Type> { typeof(Event) }));

        reported.Clear();
        var factory = Scope.ServiceProvider.GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<Slotter.Data.ApplicationDbContext>>();
        await using (var db = await factory.CreateDbContextAsync())
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            db.ResourceGroups.Add(new ResourceGroup { Name = "Rolled back" });
            await db.SaveChangesAsync();
            await transaction.RollbackAsync();
        }

        Assert.Empty(reported);

        // Committed in a transaction: reported once on commit, and the query cache no longer serves the old group list.
        Assert.Equal([TestGroups.Name], (await _calendar.GetGroupsAsync()).Select(g => g.Name));
        await using (var db = await factory.CreateDbContextAsync())
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            db.Resources.Single().Group = new ResourceGroup { Name = "Committed" };
            await db.SaveChangesAsync();
            Assert.Empty(reported);
            await transaction.CommitAsync();
        }

        Assert.Contains(Assert.Single(reported), t => t == typeof(ResourceGroup));
        Assert.Equal(["Committed"], (await _calendar.GetGroupsAsync()).Select(g => g.Name));
    }

    [Fact]
    public async Task Blocked_member_shows_in_its_set_row_without_its_name()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = 2);
        var right = (await Resources.GetMembersAsync(printer))[1].Id;
        var blocks = Scope.ServiceProvider.GetRequiredService<Slotter.BlockedTimes.BlockedTimeService>();
        Assert.True((await blocks.SaveAsync(Admin, null, null,
            new Slotter.BlockedTimes.BlockedTimeInput([right], At(Monday, "08:00"), At(Monday, "18:00"), null, "Broken nozzle"))).Succeeded);

        var day = await _calendar.GetDayAsync(P(Jdoe), Monday, []);

        var row = Assert.Single(day.Resources);
        Assert.Equal("Prusa MK4", row.Name);
        var entry = Assert.Single(row.Rows.SelectMany(r => r), e => e.Kind == CalendarEntryKind.Blocked);
        Assert.Equal(("Broken nozzle", 1, 2), (entry.Reason, entry.Blocked, entry.Instances));
        Assert.DoesNotContain(await _calendar.GetResourcesAsync(), r => r.Name.StartsWith("Prusa MK4 "));
    }
}
