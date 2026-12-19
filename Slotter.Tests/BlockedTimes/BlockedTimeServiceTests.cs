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

    private async Task<int> BlockAsync(BlockedTimeInput input, IReadOnlyDictionary<int, bool>? cancel = null)
    {
        var result = await _service.SaveAsync(Admin, null, null, input, cancel);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)) + string.Join(", ", result.Conflicts.Select(c => c.BookingId)));
        return result.Id!.Value;
    }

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

        var result = await _service.SaveAsync(Admin, null, null, input, null);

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
            Assert.Single((await _service.SaveAsync(Admin, 999, Monday, Input(At(Monday, "08:00"), null, "x", laser), null)).Problems).Code);
        Assert.Equal(BlockedTimeProblemCode.ResourceNotFound,
            Assert.Single((await _service.SaveAsync(Admin, null, null, Input(At(Monday, "08:00"), null, "x", 999), null)).Problems).Code);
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

        Assert.Equal(BlockedTimeProblemCode.NotAllowed, (await _service.SaveAsync(P(Anna), null, null, input, null)).Problems.Single().Code);
        Assert.Null(await _service.GetAllAsync(P(Anna), new BlockedTimeFilter()));
        Assert.True((await _service.SaveAsync(P(Ben), null, null, input, null)).Succeeded);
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
        await BlockAsync(oneInstance, new Dictionary<int, bool> { [first] = false });
        Assert.Equal([BookingProblemCode.Blocked],
            Codes(await Bookings.CreateAsync(P(Anna), Request(Anna, At(Monday, "15:00"), At(Monday, "16:00"), printer))));
    }

    [Fact]
    public async Task Conflicting_bookings_are_listed_and_nothing_saved_before_the_choice()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = 2);
        var booking = await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser);
        await BookAsync(Anna, At(Wednesday, "13:00"), At(Wednesday, "14:00"), printer);

        var result = await _service.SaveAsync(Admin, null, null,
            Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser) with { ResourceIds = [laser] }, null);
        var partial = await _service.SaveAsync(Admin, null, null,
            Input(At(Wednesday, "08:00"), At(Wednesday, "18:00"), "Maintenance", printer) with { Instances = 1 }, null);

        var conflict = Assert.Single(result.Conflicts);
        Assert.Equal((booking, "jdoe", At(Wednesday, "13:00")), (conflict.BookingId, conflict.User!.UserName, conflict.Start));
        Assert.Equal("Laser cutter", conflict.Resource);
        Assert.Null(result.Id);
        Assert.True(partial.Succeeded);
        await using var db = await DbAsync();
        Assert.Single(db.BlockedTimes);
    }

    [Fact]
    public async Task Keep_and_cancel()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var kept = await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser);
        var cancelled = await BookAsync(Anna, At(Wednesday, "15:00"), At(Wednesday, "16:00"), laser);
        F.Emails.Sent.Clear();

        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser),
            new Dictionary<int, bool> { [kept] = false, [cancelled] = true });

        Assert.False((await LoadAsync(kept))!.IsCancelled);
        var booking = (await LoadAsync(cancelled))!;
        Assert.Equal((true, Admin.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value), (booking.IsCancelled, booking.CancelledById));
        Assert.Equal((At(Wednesday, "13:00"), At(Wednesday, "14:00")), ((await LoadAsync(kept))!.Start, (await LoadAsync(kept))!.End));
        Assert.Equal(BookingChangeKind.Cancelled, (await Bookings.GetAsync(Admin, cancelled))!.History[0].Kind);
        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal((EmailTypes.BookingCancelled, "anna@example.org"), (mail.Type, mail.To.Address));
        Assert.Contains("Cancelled because of the blocked time:", mail.TextBody);
        Assert.Contains("Out of order", mail.TextBody);
        Assert.Contains((await F.EventsAsync()), e => e.Type == EventTypes.Bookings.Cancelled && e.SubjectId == cancelled.ToString());
        Assert.NotNull(await _service.GetAsync(Admin, id));
    }

    [Fact]
    public async Task Cancel_ignores_the_cancellation_deadline()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.CancellationDeadlineMinutes = null);
        var booking = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        await BlockAsync(Input(At(Monday, "08:00"), At(Monday, "18:00"), "Out of order", laser), new Dictionary<int, bool> { [booking] = true });

        Assert.True((await LoadAsync(booking))!.IsCancelled);
    }

    [Fact]
    public async Task New_booking_meanwhile_saves_nothing_and_lists_both()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var first = await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser);
        var input = Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser);
        var listed = await _service.SaveAsync(Admin, null, null, input, null);
        var second = await BookAsync(Anna, At(Wednesday, "15:00"), At(Wednesday, "16:00"), laser);

        var result = await _service.SaveAsync(Admin, null, null, input, listed.Conflicts.ToDictionary(c => c.BookingId, _ => true));

        Assert.Equal([first, second], result.Conflicts.Select(c => c.BookingId));
        Assert.False((await LoadAsync(first))!.IsCancelled);
        await using var db = await DbAsync();
        Assert.Empty(db.BlockedTimes);
    }

    [Fact]
    public async Task Kept_booking_note_can_change_but_not_move()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var booking = await BookAsync(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser);
        await BlockAsync(Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser), new Dictionary<int, bool> { [booking] = false });

        var note = await ChangeAsync(Assistant, booking, Request(Jdoe, At(Wednesday, "13:00"), At(Wednesday, "14:00"), laser) with { Note = "Bring files" });
        var moved = await ChangeAsync(Assistant, booking, Request(Jdoe, At(Wednesday, "15:00"), At(Wednesday, "16:00"), laser));

        Assert.True(note.Succeeded, string.Join(", ", note.Problems));
        Assert.Equal([BookingProblemCode.Blocked], Codes(moved));
    }

    [Fact]
    public async Task Extend_into_a_booking_lists_it()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Wednesday, "18:00"), "Out of order", laser));
        var booking = await BookAsync(Anna, At(Monday.AddDays(3), "13:00"), At(Monday.AddDays(3), "14:00"), laser);
        var current = (await _service.GetAsync(Admin, id))!;

        var result = await _service.SaveAsync(Admin, id, current.ChangedAt, Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser), null);

        Assert.Equal([booking], result.Conflicts.Select(c => c.BookingId));
    }

    [Fact]
    public async Task Change_lists_only_bookings_that_conflict_because_of_the_change()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var kept = await BookAsync(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), laser);
        var later = await BookAsync(Anna, At(Monday.AddDays(3), "13:00"), At(Monday.AddDays(3), "14:00"), laser);
        var id = await BlockAsync(Input(At(Monday, "08:00"), At(Wednesday, "18:00"), "Out of order", laser),
            new Dictionary<int, bool> { [kept] = false });

        var reasonOnly = await SaveAgainAsync(id, Input(At(Monday, "08:00"), At(Wednesday, "18:00"), "Broken laser tube", laser));
        var extended = await SaveAgainAsync(id, Input(At(Monday, "08:00"), At(Friday, "18:00"), "Broken laser tube", laser));
        var other = await _service.SaveAsync(Admin, null, null, Input(At(Monday, "10:00"), At(Monday.AddDays(1), "18:00"), "Workshop", laser), null);

        Assert.True(reasonOnly.Succeeded);
        Assert.Equal([later], extended.Conflicts.Select(c => c.BookingId));
        Assert.True(other.Succeeded, "A booking kept for another blocked time is not listed again.");
    }

    private async Task<BlockedTimeResult> SaveAgainAsync(int id, BlockedTimeInput input) =>
        await _service.SaveAsync(Admin, id, (await _service.GetAsync(Admin, id))!.ChangedAt, input, null);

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
        Assert.True((await _service.SaveAsync(Admin, id, opened, Input(At(Monday, "08:00"), null, "Broken laser tube", laser), null)).Succeeded);

        var stale = await _service.SaveAsync(Admin, id, opened, Input(At(Monday, "08:00"), null, "Other", laser), null);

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
        var printing = (await groups.SaveAsync(Admin, new ResourceGroup { Name = "3D printing" })).Id!.Value;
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
        var id = await _service.SaveAsync(P(AdminUser), null, null, Input(At(Monday, "08:00"), At(Friday, "18:00"), "Out of order", laser), null);
        var current = (await _service.GetAsync(Admin, id.Id!.Value))!;
        await _service.SaveAsync(Admin, current.Id, current.ChangedAt, Input(At(Monday, "08:00"), null, "Broken", laser), null);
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
        var result = await _service.SaveAsync(P(Ben), null, null, Input(At(Monday, "08:00"), null, "Broken", laser), null);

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
