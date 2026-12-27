using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Resources;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Tests.Bookings;
using Slotter.Users;

namespace Slotter.Tests.BlockedTimes;

public sealed class BlockedTimeServiceTests : BookingTestBase
{
    private readonly BlockedTimeService _service;

    public BlockedTimeServiceTests() => _service = Scope.ServiceProvider.GetRequiredService<BlockedTimeService>();

    private static DateTime Wednesday => Monday.AddDays(2);

    private static DateTime Friday => Monday.AddDays(4);

    private static BlockedTimeInput Input(DateTime start, DateTime? end, string reason, params int[] resources) =>
        new(resources, start, end, null, reason);

    private async Task<int> BlockAsync(BlockedTimeInput input)
    {
        var result = await _service.SaveAsync(Admin, null, null, input);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    private async Task<List<int>> ConflictsAsync(int id) => (await _service.GetConflictsAsync(Admin, id))!.Select(c => c.BookingId).ToList();

    private static List<BookingProblemCode> Codes(BookingResult r) => r.Problems.Select(p => p.Code).ToList();

    [Fact]
    public async Task Create_and_read()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");

        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Friday, "18:00"), "  Out of order ", laser));

        var item = (await _service.GetAsync(Admin, id))!;
        Assert.Equal(["Laser cutter"], item.Resources);
        Assert.Equal((At(Monday, "08:00"), (DateTime?)At(Friday, "18:00"), (int?)null, "Out of order", "admin"),
            (item.Start, item.End, item.Instances, item.Reason, item.CreatedBy!.UserName));
    }

    [Theory]
    [InlineData(new int[0], "10:00", "11:00", "x", null, BlockedTimeProblemCode.NoResource, BlockedTimeFields.Resources)]
    [InlineData(new[] { 0 }, "10:00", "09:00", "x", null, BlockedTimeProblemCode.EndBeforeStart, BlockedTimeFields.End)]
    [InlineData(new[] { 0 }, "10:00", "11:00", " ", null, BlockedTimeProblemCode.ReasonRequired, BlockedTimeFields.Reason)]
    [InlineData(new[] { 0 }, "10:00", "11:00", "x", 0, BlockedTimeProblemCode.InstancesOutOfRange, BlockedTimeFields.Instances)]
    [InlineData(new[] { 0 }, "10:00", "11:00", "x", 100, BlockedTimeProblemCode.InstancesOutOfRange, BlockedTimeFields.Instances)]
    public async Task Validation(int[] resources, string start, string end, string reason, int? instances, BlockedTimeProblemCode code,
        string field)
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var input = new BlockedTimeInput(resources.Select(_ => laser).ToList(), At(Monday, start), At(Monday, end), instances, reason);

        var result = await _service.SaveAsync(Admin, null, null, input);

        Assert.Equal(new BlockedTimeProblem(code, field), Assert.Single(result.Problems));
        await using var db = await DbAsync();
        Assert.Empty(db.BlockedTimes);
    }

    [Fact]
    public void Reason_too_long()
    {
        var result = BlockedTimeService.Validate(new BlockedTimeInput([1], Monday, null, null, new string('x', BlockedTime.ReasonMaxLength + 1)));
        Assert.Equal(BlockedTimeProblemCode.ReasonTooLong, Assert.Single(result).Code);
    }

    [Fact]
    public async Task Unknown_blocked_time_or_resource_and_missing_permission_are_refused()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BlockAsync(Input(At(Monday, "08:00"), null, "Broken", laser));

        Assert.Null(await _service.GetAsync(P(Anna), id));
        Assert.Equal(BlockedTimeProblemCode.NotAllowed, Assert.Single((await _service.EndNowAsync(P(Anna), id)).Problems).Code);
        Assert.Equal(BlockedTimeProblemCode.NotAllowed, Assert.Single((await _service.DeleteAsync(P(Anna), id)).Problems).Code);
        Assert.Equal(BlockedTimeProblemCode.NotFound, Assert.Single((await _service.EndNowAsync(Admin, 999)).Problems).Code);
        Assert.Equal(BlockedTimeProblemCode.NotFound, Assert.Single((await _service.DeleteAsync(Admin, 999)).Problems).Code);
        Assert.Equal(BlockedTimeProblemCode.NotFound,
            Assert.Single((await _service.SaveAsync(Admin, 999, Monday, Input(At(Monday, "08:00"), null, "x", laser))).Problems).Code);
        Assert.Equal(BlockedTimeProblemCode.ResourceNotFound,
            Assert.Single((await _service.SaveAsync(Admin, null, null, Input(At(Monday, "08:00"), null, "x", 999))).Problems).Code);
    }

    [Fact]
    public async Task Requires_permission_independent_of_manage_resources()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var roles = F.Roles(Scope);
        var resourceRole = (await roles.SaveAsync(Admin, null, "Resource admin", [Permissions.ManageResources])).Id!;
        var blockRole = (await roles.SaveAsync(Admin, null, "Blocker", [Permissions.ManageBlockedTimes])).Id!;
        Assert.True((await roles.AddMemberAsync(Admin, resourceRole, Anna.Id)).Succeeded);
        Assert.True((await roles.AddMemberAsync(Admin, blockRole, Ben.Id)).Succeeded);
        var input = Input(At(Monday, "08:00"), null, "Broken", laser);

        Assert.Equal(BlockedTimeProblemCode.NotAllowed, (await _service.SaveAsync(P(Anna), null, null, input)).Problems.Single().Code);
        Assert.Null(await _service.GetAllAsync(P(Anna), new BlockedTimeFilter()));
        Assert.True((await _service.SaveAsync(P(Ben), null, null, input)).Succeeded);
    }

    [Fact]
    public async Task Booking_over_a_blocked_time_is_rejected_for_everyone()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await BlockAsync(Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser));

        var own = await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser));
        var admin = await Bookings.CreateAsync(Admin, Request(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser));

        var problem = Assert.Single(own.Problems);
        Assert.Equal(new BookingProblem(BookingProblemCode.Blocked, "Laser cutter", Field: BookingFields.Interval, From: At(Monday, "08:00"),
            To: At(Friday, "18:00"), Reason: "Out of order"), problem);
        Assert.Equal([BookingProblemCode.Blocked], Codes(admin));
    }

    [Fact]
    public async Task Open_end_problem_and_no_free_starts()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4");
        await BlockAsync(Input(At(Wednesday, "08:00"), null, "Broken nozzle", printer));

        var result = await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Friday.AddDays(7), "13:00"), At(Friday.AddDays(7), "14:00"), printer));
        var free = await Bookings.GetFreeStartsAsync(P(Jdoe), [printer], 60, Monday, Friday);

        Assert.Equal([BookingProblemCode.BlockedOpenEnd], Codes(result));
        Assert.Null(result.Problems[0].To);
        Assert.NotEmpty(free[Monday.AddDays(1)]);
        Assert.Empty(free[Wednesday]);
        Assert.Empty(free[Friday]);
    }

    [Fact]
    public async Task Partial_blocks_add_up()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = 2);
        var oneInstance = Input(At(Monday, "08:00"), At(Monday, "18:00"), "Maintenance", printer) with { Instances = 1 };
        await BlockAsync(oneInstance);

        var first = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer);
        var second = await Bookings.CreateAsync(P(Anna), Request(Anna, At(Monday, "13:30"), At(Monday, "14:30"), printer));
        var text = InCulture("en", () => BookingProblemText.Format(L, second.Problems.Single()));
        Assert.StartsWith("Prusa MK4 is blocked Mon ", text);
        Assert.Contains("1/4/2027", text);
        Assert.EndsWith(": Maintenance", text);

        // The second block takes the last instance; the booking of jdoe now conflicts and is kept.
        Assert.Equal([first], await ConflictsAsync(await BlockAsync(oneInstance)));
        Assert.Equal([BookingProblemCode.Blocked],
            Codes(await Bookings.CreateAsync(P(Anna), Request(Anna, At(Monday, "15:00"), At(Monday, "16:00"), printer))));
    }

    private async Task<(int Printer, List<int> Instances)> PrinterAsync(int instances)
    {
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = instances);
        return (printer, (await Resources.GetAsync(printer))!.NamedInstances.Select(i => i.Id).ToList());
    }

    [Fact]
    public async Task Selected_instances_are_counted_once_across_overlapping_blocks()
    {
        await InitAsync();
        var (printer, instances) = await PrinterAsync(3);
        await BlockAsync(Input(At(Monday, "08:00"), At(Monday, "18:00"), "Broken nozzle", printer) with { InstanceIds = [instances[0]] });
        await BlockAsync(Input(At(Monday, "13:00"), At(Monday, "15:00"), "Firmware", printer) with { InstanceIds = [instances[0], instances[1]] });

        // 13:00–15:00 two instances are blocked, one is free.
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer);
        Assert.Equal([BookingProblemCode.Blocked],
            Codes(await Bookings.CreateAsync(P(Anna), Request(Anna, At(Monday, "13:30"), At(Monday, "14:30"), printer))));
        await BookAsync(Anna, At(Monday, "16:00"), At(Monday, "17:00"), printer);
    }

    [Fact]
    public async Task Selected_instances_and_a_number_add_up()
    {
        await InitAsync();
        var (printer, instances) = await PrinterAsync(3);
        await BlockAsync(Input(At(Monday, "08:00"), At(Monday, "18:00"), "Broken nozzle", printer) with { InstanceIds = [instances[0]] });
        var booking = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer);

        var result = await _service.SaveAsync(Admin, null, null,
            Input(At(Monday, "08:00"), At(Monday, "18:00"), "Calibration", printer) with { Instances = 2 });

        Assert.Equal((true, 1), (result.Succeeded, result.ConflictCount));
        Assert.Equal([booking], await ConflictsAsync(result.Id!.Value));
    }

    [Fact]
    public async Task Selected_instances_are_stored_and_listed_with_their_names()
    {
        await InitAsync();
        var (printer, instances) = await PrinterAsync(3);
        var laser = await CreateResourceAsync("Laser cutter");

        var id = await BlockAsync(Input(At(Monday, "08:00"), null, "Broken nozzle", printer, laser) with { Instances = 2, InstanceIds = [instances[2], instances[0]] });

        var item = (await _service.GetAsync(Admin, id))!;
        Assert.Null(item.Instances);
        Assert.Equal([(printer, (int?)instances[0], "1"), (printer, instances[2], "3")], item.Selected.Select(i => (i.ResourceId, i.InstanceId, i.Name)));
        var created = (await F.EventsAsync()).Single(e => e.Type == EventTypes.Resources.BlockedTimeCreated);
        var current = (await _service.GetAsync(Admin, id))!;
        await _service.SaveAsync(Admin, id, current.ChangedAt, Input(At(Monday, "08:00"), null, "Broken nozzle", printer, laser) with { InstanceIds = [instances[1]] });
        var changed = (await F.EventsAsync()).Single(e => e.Type == EventTypes.Resources.BlockedTimeChanged);
        Assert.Equal("Instances: Prusa MK4: 1, 3 → Prusa MK4: 2", changed.Details[EventDetailKeys.Changes]);
        Assert.NotNull(created);
    }

    [Fact]
    public async Task Selected_mode_needs_an_instance_of_each_resource_with_several()
    {
        await InitAsync();
        var (printer, _) = await PrinterAsync(2);
        var laser = await CreateResourceAsync("Laser cutter");

        var result = await _service.SaveAsync(Admin, null, null, Input(At(Monday, "08:00"), null, "x", printer, laser) with { InstanceIds = [] });

        Assert.Equal(new BlockedTimeProblem(BlockedTimeProblemCode.InstanceRequired, BlockedTimeFields.Instances), Assert.Single(result.Problems));
    }

    [Fact]
    public async Task Booking_page_shows_selected_instances_as_a_hint()
    {
        await InitAsync();
        var (printer, instances) = await PrinterAsync(2);
        await BlockAsync(Input(At(Monday, "08:00"), At(Monday, "18:00"), "Broken nozzle", printer) with { InstanceIds = [instances[1]] });

        var notice = Assert.Single(await Bookings.GetBlockedTimesAsync([printer], Monday, Monday.AddDays(7)));

        Assert.Equal(("Prusa MK4 2", "Broken nozzle"), (notice.Subject, notice.Reason));
        Assert.False(notice.ConflictsWith(printer, At(Monday, "10:00"), At(Monday, "11:00")));
    }

    [Fact]
    public async Task Conflicting_bookings_are_kept_counted_and_listed()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = 2);
        var booking = await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser);
        await BookAsync(Anna, At(Wednesday, "13:00"), At(Wednesday, "14:00"), printer);

        var result = await _service.SaveAsync(Admin, null, null, Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser));
        var partial = await _service.SaveAsync(Admin, null, null,
            Input(At(Wednesday, "08:00"), At(Wednesday, "18:00"), "Maintenance", printer) with { Instances = 1 });

        Assert.Equal((true, 1), (result.Succeeded, result.ConflictCount));
        Assert.Equal((true, 0), (partial.Succeeded, partial.ConflictCount));
        var conflict = Assert.Single((await _service.GetConflictsAsync(Admin, result.Id!.Value))!);
        Assert.Equal((booking, "jdoe", "Laser cutter", At(Wednesday, "13:00"), At(Wednesday, "14:00")),
            (conflict.BookingId, conflict.User!.UserName, conflict.Resource, conflict.Start, conflict.End));
        Assert.Empty((await _service.GetConflictsAsync(Admin, partial.Id!.Value))!);
        var stored = (await LoadAsync(booking))!;
        Assert.Equal((At(Wednesday, "13:00"), false), (stored.Start, stored.IsCancelled));
    }

    [Fact]
    public async Task Cancelled_and_ended_bookings_do_not_conflict()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var cancelled = await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser);
        Assert.True((await Bookings.CancelAsync(Admin, cancelled)).Succeeded);
        var ended = await BookAsync(Anna, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser));
        Assert.Equal([ended], await ConflictsAsync(id));

        F.Time.SetLocal(At(Monday, "14:00"));

        Assert.Empty(await ConflictsAsync(id));
    }

    [Fact]
    public async Task Conflicts_need_permission_and_an_existing_block()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var booking = await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser);
        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser));

        Assert.Null(await _service.GetConflictsAsync(P(Anna), id));
        Assert.Null(await _service.GetConflictsAsync(Admin, 999));
        Assert.Equal(BlockedTimeProblemCode.NotAllowed, Assert.Single((await _service.CancelConflictingAsync(P(Anna), id, booking)).Problems).Code);
        Assert.Equal(BlockedTimeProblemCode.NotFound, Assert.Single((await _service.CancelConflictingAsync(Admin, 999, booking)).Problems).Code);
        Assert.False((await LoadAsync(booking))!.IsCancelled);
    }

    [Fact]
    public async Task Cancel_a_conflicting_booking()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var kept = await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser);
        var cancelled = await BookAsync(Anna, At(Wednesday, "15:00"), At(Wednesday, "16:00"), laser);
        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser));
        F.Emails.Sent.Clear();

        Assert.True((await _service.CancelConflictingAsync(Admin, id, cancelled)).Succeeded);

        Assert.False((await LoadAsync(kept))!.IsCancelled);
        var booking = (await LoadAsync(cancelled))!;
        Assert.Equal((true, Admin.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value), (booking.IsCancelled, booking.CancelledById));
        Assert.Equal(BookingChangeKind.Cancelled, (await Bookings.GetAsync(Admin, cancelled))!.History[0].Kind);
        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal((EmailTypes.BookingCancelled, "anna@example.org"), (mail.Type, mail.To.Address));
        Assert.Contains("Cancelled because of the block:", mail.TextBody);
        Assert.Contains("Out of order", mail.TextBody);
        Assert.Contains((await F.EventsAsync()), e => e.Type == EventTypes.Bookings.Cancelled && e.SubjectId == cancelled.ToString());
        Assert.Equal([kept], await ConflictsAsync(id));
    }

    [Fact]
    public async Task Cancel_ignores_the_cancellation_deadline()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.CancellationDeadlineMinutes = null);
        var booking = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Monday, "18:00"), "Out of order", laser));

        Assert.True((await _service.CancelConflictingAsync(Admin, id, booking)).Succeeded);

        Assert.True((await LoadAsync(booking))!.IsCancelled);
    }

    [Fact]
    public async Task Cancel_is_rejected_when_the_booking_no_longer_conflicts()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var booking = await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser);
        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser));
        Assert.True((await SaveAgainAsync(id, Input(At(Monday, "08:00"), At(Monday.AddDays(1), "18:00"), "Out of order", laser))).Succeeded);
        F.Emails.Sent.Clear();

        var result = await _service.CancelConflictingAsync(Admin, id, booking);

        Assert.Equal(BlockedTimeProblemCode.NoLongerConflicting, Assert.Single(result.Problems).Code);
        Assert.False((await LoadAsync(booking))!.IsCancelled);
        Assert.Empty(F.Emails.Sent);
        Assert.Equal(BlockedTimeProblemCode.NoLongerConflicting, Assert.Single((await _service.CancelConflictingAsync(Admin, id, 999)).Problems).Code);
    }

    [Fact]
    public async Task Kept_booking_note_can_change_but_not_move()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var booking = await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser);
        await BlockAsync(Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser));

        var note = await ChangeAsync(Assistant, booking, Request(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser) with { Note = "Bring files" });
        var moved = await ChangeAsync(Assistant, booking, Request(Jdoe, At(Wednesday, "15:00"), At(Wednesday, "16:00"), laser));

        Assert.True(note.Succeeded, string.Join(", ", note.Problems));
        Assert.Equal([BookingProblemCode.Blocked], Codes(moved));
    }

    [Fact]
    public async Task Extend_into_a_booking_saves_and_counts_it()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Wednesday, "18:00"), "Out of order", laser));
        var booking = await BookAsync(Anna, At(Monday.AddDays(3), "13:00"), At(Monday.AddDays(3), "14:00"), laser);

        var result = await SaveAgainAsync(id, Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser));

        Assert.Equal((true, 1), (result.Succeeded, result.ConflictCount));
        Assert.Equal([booking], await ConflictsAsync(id));
    }

    [Fact]
    public async Task All_current_conflicts_are_listed_also_on_other_blocks()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var booking = await BookAsync(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), laser);
        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Wednesday, "18:00"), "Out of order", laser));

        var reasonOnly = await SaveAgainAsync(id, Input(At(Monday, "08:00"), At(Wednesday, "18:00"), "Broken laser tube", laser));
        var other = await _service.SaveAsync(Admin, null, null, Input(At(Monday, "10:00"), At(Monday.AddDays(1), "18:00"), "Workshop", laser));

        Assert.Equal((true, 1), (reasonOnly.Succeeded, reasonOnly.ConflictCount));
        Assert.Equal((true, 1), (other.Succeeded, other.ConflictCount));
        Assert.Equal([booking], await ConflictsAsync(id));
        Assert.Equal([booking], await ConflictsAsync(other.Id!.Value));
    }

    private async Task<BlockedTimeResult> SaveAgainAsync(int id, BlockedTimeInput input) =>
        await _service.SaveAsync(Admin, id, (await _service.GetAsync(Admin, id))!.ChangedAt, input);

    [Fact]
    public async Task End_now_at_the_start_is_rejected()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BlockAsync(Input(At(Monday, "09:00"), null, "Broken", laser));

        Assert.Equal(BlockedTimeProblemCode.NotRunning, (await _service.EndNowAsync(Admin, id)).Problems.Single().Code);
        Assert.Null((await _service.GetAsync(Admin, id))!.End);
    }

    [Fact]
    public async Task Booking_page_shows_no_notice_for_a_partial_block()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = 2);
        await BlockAsync(Input(At(Monday, "08:00"), At(Monday, "18:00"), "Maintenance", printer) with { Instances = 1 });
        await BlockAsync(Input(At(Monday, "10:00"), At(Monday, "12:00"), "All", printer) with { Instances = 2 });

        var notice = Assert.Single(await Bookings.GetBlockedTimesAsync([printer], Monday, Monday.AddDays(7)));

        Assert.Equal("All", notice.Reason);
    }

    [Fact]
    public async Task Concurrent_edit_is_rejected()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BlockAsync(Input(At(Monday, "08:00"), null, "Broken", laser));
        var opened = (await _service.GetAsync(Admin, id))!.ChangedAt;
        F.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await _service.SaveAsync(Admin, id, opened, Input(At(Monday, "08:00"), null, "Broken laser tube", laser))).Succeeded);

        var stale = await _service.SaveAsync(Admin, id, opened, Input(At(Monday, "08:00"), null, "Other", laser));

        Assert.Equal(BlockedTimeProblemCode.ChangedMeanwhile, stale.Problems.Single().Code);
        Assert.Equal("Broken laser tube", (await _service.GetAsync(Admin, id))!.Reason);
    }

    [Fact]
    public async Task End_now_makes_the_resource_bookable_again()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4");
        var id = await BlockAsync(Input(At(Monday, "08:00"), null, "Broken nozzle", printer));
        F.Time.SetLocal(At(Wednesday, "10:15"));

        Assert.True((await _service.EndNowAsync(Admin, id)).Succeeded);

        Assert.Equal(At(Wednesday, "10:15"), (await _service.GetAsync(Admin, id))!.End);
        await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), printer);
        Assert.Equal(BlockedTimeProblemCode.NotRunning, (await _service.EndNowAsync(Admin, id)).Problems.Single().Code);
    }

    [Fact]
    public async Task List_filters()
    {
        await InitAsync();
        var groups = Scope.ServiceProvider.GetRequiredService<ResourceGroupService>();
        var printing = (await groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = Lab, Name = "3D printing" })).Id!.Value;
        var printer = await CreateResourceAsync("Prusa MK4", r => r.GroupId = printing);
        var laser = await CreateResourceAsync("Laser cutter");
        var past = await BlockAsync(Input(Monday.AddDays(-3), Monday.AddDays(-2), "Past", laser));
        var upcoming = await BlockAsync(Input(Wednesday, Friday, "Upcoming", laser));
        var running = await BlockAsync(Input(Monday.AddHours(8), null, "Running", printer));

        async Task<List<int>> Ids(BlockedTimeFilter filter) => (await _service.GetAllAsync(Admin, filter))!.Select(b => b.Id).ToList();

        Assert.Equal([upcoming, running], await Ids(new BlockedTimeFilter()));
        Assert.Equal([past], await Ids(new BlockedTimeFilter(Period: BlockedTimePeriod.Past)));
        Assert.Equal([upcoming, running, past], await Ids(new BlockedTimeFilter(Period: BlockedTimePeriod.All)));
        Assert.Equal([running], await Ids(new BlockedTimeFilter(GroupId: printing)));
        Assert.Equal([upcoming], await Ids(new BlockedTimeFilter(ResourceId: laser)));
        Assert.True((await _service.GetAllAsync(Admin, new BlockedTimeFilter()))!.Single(b => b.Id == running).IsRunning);
    }

    [Fact]
    public async Task Blocked_times_are_not_bookings()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await BlockAsync(Input(At(Monday, "14:00"), At(Monday, "17:00"), "Workshop", laser));

        var page = await Bookings.GetAllAsync(Admin, new BookingFilter(), 0, 10);

        Assert.Equal(0, page!.Total);
        Assert.Empty(F.Emails.Sent);
    }

    [Fact]
    public async Task Events_with_old_and_new_values()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await _service.SaveAsync(P(AdminUser), null, null, Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser));
        var current = (await _service.GetAsync(Admin, id.Id!.Value))!;
        await _service.SaveAsync(Admin, current.Id, current.ChangedAt, Input(At(Monday, "08:00"), null, "Broken", laser));
        await _service.DeleteAsync(Admin, current.Id);

        var events = (await F.EventsAsync()).Where(e => e.SubjectType == SubjectTypes.BlockedTime).OrderBy(e => e.Id).ToList();

        Assert.Equal([EventTypes.Resources.BlockedTimeCreated, EventTypes.Resources.BlockedTimeChanged, EventTypes.Resources.BlockedTimeDeleted],
            events.Select(e => e.Type));
        Assert.All(events, e => Assert.Equal(("admin", "Laser cutter", EventCategory.Resources), (e.ActorName, e.SubjectName, e.Category)));
        Assert.Equal("Out of order", events[0].Details[EventDetailKeys.BlockReason]);
        Assert.Equal("2027-01-04 08:00 – 2027-01-08 18:00", events[0].Details[EventDetailKeys.Interval]);
        Assert.Equal("End: 2027-01-08 18:00 → –; Reason: Out of order → Broken", events[1].Details[EventDetailKeys.Changes]);
        Assert.Equal("admin blocked Laser cutter (2027-01-04 08:00 – 2027-01-08 18:00): Out of order", InCulture("en", () => EventText.Format(L, events[0])));
    }

    [Fact]
    public async Task Deleting_a_resource_removes_it_from_blocked_times()
    {
        await InitAsync();
        var old = await CreateResourceAsync("Old printer");
        var laser = await CreateResourceAsync("Laser cutter");
        var shared = await BlockAsync(Input(At(Monday, "08:00"), null, "Moving", old, laser));
        var single = await BlockAsync(Input(At(Monday, "08:00"), null, "Broken", old));

        Assert.True((await Bookings.DeleteResourceAsync(Admin, old)).Succeeded);

        Assert.Equal(["Laser cutter"], (await _service.GetAsync(Admin, shared))!.Resources);
        Assert.Null(await _service.GetAsync(Admin, single));
        var events = (await F.EventsAsync()).Where(e => e.SubjectType == SubjectTypes.BlockedTime && e.Type != EventTypes.Resources.BlockedTimeCreated)
            .ToDictionary(e => e.SubjectId!);
        Assert.Equal(EventTypes.Resources.BlockedTimeChanged, events[shared.ToString()].Type);
        Assert.Equal("Resources: Laser cutter, Old printer → Laser cutter", events[shared.ToString()].Details[EventDetailKeys.Changes]);
        Assert.Equal((EventTypes.Resources.BlockedTimeDeleted, "Old printer"), (events[single.ToString()].Type, events[single.ToString()].SubjectName));
    }

    [Fact]
    public async Task Deleting_the_creator_keeps_the_blocked_time()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var role = (await F.Roles(Scope).SaveAsync(Admin, null, "Blocker", [Permissions.ManageBlockedTimes])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, role, Ben.Id)).Succeeded);
        var result = await _service.SaveAsync(P(Ben), null, null, Input(At(Monday, "08:00"), null, "Broken", laser));

        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(Admin, Ben.Id, true)).Succeeded);

        var item = (await _service.GetAsync(Admin, result.Id!.Value))!;
        Assert.Null(item.CreatedBy);
    }

    [Fact]
    public async Task Booking_page_notices()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Prusa MK4");
        await BlockAsync(Input(At(Monday, "08:00"), null, "Out of order", laser));
        await BlockAsync(Input(Monday.AddMonths(2), Monday.AddMonths(2).AddDays(1), "Later", laser));
        await BlockAsync(Input(At(Monday, "08:00"), null, "Other resource", printer));

        var notices = await Bookings.GetBlockedTimesAsync([laser], new DateTime(2027, 1, 1), new DateTime(2027, 2, 1));

        Assert.Equal([new BlockedTimeNotice(laser, "Laser cutter", At(Monday, "08:00"), null, "Out of order")], notices);
    }

    private IStringLocalizer<AppStrings> L => Scope.ServiceProvider.GetRequiredService<IStringLocalizer<AppStrings>>();

    private static string InCulture(string name, Func<string> format)
    {
        var (culture, ui) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(name);
            return format();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, ui);
        }
    }

    private async Task<ApplicationDbContext> DbAsync() =>
        await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
}
