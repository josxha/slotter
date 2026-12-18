using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.OpeningHours;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Blocked times through <see cref="BlockedTimeService"/>. "an authorized user" is "assistant" with "Manage blocked times", "Book for
/// others" and "View bookings"; other users hold "Book resources". Resources are open Monday–Friday 12:00–18:00. "Monday" is today
/// (09:00); "Monday–Friday" means Monday 08:00 to Friday 18:00.
/// </summary>
[Binding]
[Scope(Feature = "blocked-times")]
public sealed class BlockedTimesSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Assistant = "assistant";
    private string _resource = "Laser cutter";
    private int? _blocked;
    private BlockedTimeInput? _input;
    private BlockedTimeResult? _result;
    private readonly List<BlockedTimeResult> _results = [];
    private int? _booking;
    private Dictionary<int, bool>? _choices;
    private BookingResult? _bookingResult;
    private int? _event;

    // --- Helpers ---

    private async Task UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, userName is Assistant or "ben"
                ? [Permissions.ManageBlockedTimes, Permissions.BookForOthers, Permissions.ViewBookings]
                : [Permissions.BookResources], act: false);
        }
    }

    private async Task<int> ResourceAsync(string name, int instances = 1)
    {
        _resource = name;
        return await driver.CreateResourceAsync(name, configure: r => r.Instances = instances);
    }

    private static DateTime Week(SlotterDriver driver) => driver.Day(0, 8);

    private DateTime WeekEnd => driver.Day(4, 18);

    private async Task<BlockedTimeResult> SaveAsync(BlockedTimeInput input, int? id = null, IReadOnlyDictionary<int, bool>? choices = null,
        string actor = Assistant)
    {
        await UserAsync(actor);
        _input = input;
        DateTime? changedAt = id is null ? null : await ChangedAtAsync(id.Value);
        _result = await driver.WithAsync<BlockedTimeService, BlockedTimeResult>(s => s.SaveAsync(driver.Principal(actor), id, changedAt, input, choices));
        _results.Add(_result);
        if (_result.Succeeded)
        {
            _blocked = _result.Id;
        }

        return _result;
    }

    private async Task<BlockedTimeResult> SaveAsync(string resource, DateTime start, DateTime? end, string reason = "Out of order", int? instances = null,
        IReadOnlyDictionary<int, bool>? choices = null, string actor = Assistant) =>
        await SaveAsync(new BlockedTimeInput([await ResourceAsync(resource)], start, end, instances, reason), null, choices, actor);

    private async Task<BlockedTimeSummary?> GetAsync(int id) =>
        await driver.WithAsync<BlockedTimeService, BlockedTimeSummary?>(async s => await s.GetAsync(await driver.AdministratorAsync(), id));

    private async Task<DateTime> ChangedAtAsync(int id)
    {
        await using var db = await driver.DbAsync();
        return await db.BlockedTimes.Where(b => b.Id == id).Select(b => b.ChangedAt).SingleAsync();
    }

    private async Task<int> BlockedCountAsync()
    {
        await using var db = await driver.DbAsync();
        return await db.BlockedTimes.CountAsync();
    }

    private async Task<BookingResult> BookAsync(string userName, string resource, DateTime start, DateTime end, string? actor = null)
    {
        await UserAsync(userName);
        var request = new BookingRequest(driver.User(userName).Id, start, end, [new BookingRequestItem(driver.Resource(resource), [])]);
        var principal = actor is null ? driver.Principal(userName) : actor == "administrator" ? await driver.AdministratorAsync() : driver.Principal(actor);
        _bookingResult = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(principal, request));
        return _bookingResult;
    }

    private async Task<int> BookedAsync(string userName, string resource, DateTime start, DateTime end)
    {
        await UserAsync(userName);
        return (_booking = await driver.BookAsync(userName, resource, start, end)).Value;
    }

    private async Task<BookingDetails> BookingAsync(int id) =>
        (await driver.WithAsync<BookingService, BookingDetails?>(async s => await s.GetAsync(await driver.AdministratorAsync(), id)))!;

    private void ExpectSaved(BlockedTimeResult? result = null)
    {
        result ??= _result!;
        Assert.Empty(result.Conflicts);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private void ExpectBookingRejected()
    {
        Assert.False(_bookingResult!.Succeeded, "The booking was saved.");
        Assert.Contains(_bookingResult.Problems, p => p.Code is BookingProblemCode.Blocked or BookingProblemCode.BlockedOpenEnd);
    }

    /// <summary>"jdoe" booked Laser cutter Wednesday 13:00–14:00 and the Monday–Friday blocked time was saved keeping it.</summary>
    private async Task KeptAsync()
    {
        await ResourceAsync("Laser cutter");
        var booking = await BookedAsync("jdoe", "Laser cutter", driver.Day(2, 13), driver.Day(2, 14));
        var first = await SaveAsync("Laser cutter", Week(driver), WeekEnd);
        Assert.Contains(first.Conflicts, c => c.BookingId == booking);
        ExpectSaved(await SaveAsync("Laser cutter", Week(driver), WeekEnd, choices: new Dictionary<int, bool> { [booking] = false }));
    }

    // --- Blocked time data ---

    [When(@"^an authorized user saves ""([^""]+)"" from Monday (\d\d:\d\d) to Friday (\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task SavesPeriod(string resource, string start, string end, string reason) =>
        await SaveAsync(resource, service.At(start), service.At(end, 4), reason);

    [Then(@"^a blocked time exists for ""([^""]+)"" with that interval, all instances and reason ""([^""]+)""$")]
    public async Task Exists(string resource, string reason)
    {
        ExpectSaved();
        var blocked = (await GetAsync(_blocked!.Value))!;
        Assert.Equal([resource], blocked.Resources);
        Assert.Equal((_input!.Start, _input.End, (int?)null, reason), (blocked.Start, blocked.End, blocked.Instances, blocked.Reason));
    }

    [When(@"^an authorized user saves ""([^""]+)"" from Monday (\d\d:\d\d) without end with reason ""([^""]+)""$")]
    public async Task SavesOpenEnd(string resource, string start, string reason) => await SaveAsync(resource, service.At(start), null, reason);

    [Then(@"^""([^""]+)"" is blocked from Monday (\d\d:\d\d) on without end$")]
    public async Task BlockedOpenEnd(string resource, string start)
    {
        ExpectSaved();
        var blocked = (await GetAsync(_blocked!.Value))!;
        Assert.Equal([resource], blocked.Resources);
        Assert.Equal((service.At(start), (DateTime?)null), (blocked.Start, blocked.End));
        Assert.True(blocked.IsRunning);
    }

    [When(@"^a blocked time is saved from Monday (\d\d:\d\d) to Monday (\d\d:\d\d)$")]
    public async Task SavedBackwards(string start, string end) => await SaveAsync("Laser cutter", service.At(start), service.At(end));

    [When(@"^a blocked time is saved with an empty reason$")]
    public async Task SavedWithoutReason() => await SaveAsync("Laser cutter", Week(driver), WeekEnd, " ");

    [Then(@"^the save is rejected with a message at the (end|reason)$")]
    public async Task RejectedAt(string field)
    {
        Assert.False(_result!.Succeeded);
        Assert.Contains(_result.Problems, p => field == "end"
            ? p is { Code: BlockedTimeProblemCode.EndBeforeStart, Field: BlockedTimeFields.End }
            : p is { Code: BlockedTimeProblemCode.ReasonRequired, Field: BlockedTimeFields.Reason });
        Assert.Equal(0, await BlockedCountAsync());
    }

    // --- Not bookings ---

    [Given(@"^""([^""]+)"" is blocked Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task BlockedMonday(string resource, string start, string end, string reason) =>
        ExpectSaved(await SaveAsync(resource, service.At(start), service.At(end), reason));

    [When(@"^an authorized user opens all bookings$")]
    public async Task OpensAll() { }

    [Then(@"^no booking for ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) is listed$")]
    public async Task NoBookingListed(string resource, string start, string end)
    {
        var page = await driver.WithAsync<BookingService, BookingPage?>(s =>
            s.GetAllAsync(driver.Principal(Assistant), new BookingFilter(driver.Day(0, 0), driver.Day(0, 0), IncludeCancelled: true), 0, 100));
        Assert.NotNull(page);
        Assert.DoesNotContain(page.Items, b => b.Resources.Contains(resource));
        Assert.Equal(1, await BlockedCountAsync());
    }

    // --- Instances ---

    [Given(@"^""([^""]+)"" with (\d+) instances and a blocked time with (\d+) instance Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task PartialBlock(string resource, int instances, int blocked, string start, string end)
    {
        await ResourceAsync(resource, instances);
        ExpectSaved(await SaveAsync(resource, service.At(start), service.At(end), instances: blocked));
    }

    [When(@"^""(\w+)"" books it Monday (\d\d:\d\d)–(\d\d:\d\d) and nothing else is booked$")]
    public async Task BooksAlone(string userName, string start, string end) => await BookAsync(userName, _resource, service.At(start), service.At(end));

    [When(@"^""(\w+)"" books it Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BooksMonday(string userName, string start, string end) => await BookAsync(userName, _resource, service.At(start), service.At(end));

    [Then(@"^the booking is saved$")]
    public void BookingSaved() => Assert.True(_bookingResult!.Succeeded, string.Join(", ", _bookingResult.Problems));

    [Given(@"^""([^""]+)"" with (\d+) instance$")]
    public async Task OneInstance(string resource, int instances) => await ResourceAsync(resource, instances);

    [When(@"^a blocked time with (\d+) instances is saved for it$")]
    public async Task SavedWithInstances(int instances) => await SaveAsync(_resource, driver.Day(0, 8), driver.Day(0, 18), instances: instances);

    [Then(@"^the one instance is blocked$")]
    public async Task OneBlocked()
    {
        ExpectSaved();
        var notices = await driver.WithAsync<BookingService, List<BlockedTimeNotice>>(s =>
            s.GetBlockedTimesAsync([driver.Resource(_resource)], driver.Day(0, 0), driver.Day(1, 0)));
        var notice = Assert.Single(notices);
        Assert.Equal((1, 1), (notice.Blocked, notice.Instances));
        await BookAsync("jdoe", _resource, driver.Day(0, 13), driver.Day(0, 14));
        ExpectBookingRejected();
    }

    [Given(@"^""([^""]+)"" with (\d+) instances and two blocked times with (\d+) instance each, both Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task TwoPartial(string resource, int instances, int blocked, string start, string end)
    {
        await ResourceAsync(resource, instances);
        ExpectSaved(await SaveAsync(resource, service.At(start), service.At(end), instances: blocked));
        ExpectSaved(await SaveAsync(resource, service.At(start), service.At(end), instances: blocked));
    }

    [Then(@"^the booking is rejected$")]
    public void BookingRejected() => ExpectBookingRejected();

    // --- Conflicting bookings ---

    [Given(@"^""(\w+)"" has booked ""([^""]+)"" Wednesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task HasBooked(string userName, string resource, string start, string end)
    {
        await ResourceAsync(resource);
        await BookedAsync(userName, resource, service.At(start, 2), service.At(end, 2));
    }

    [When(@"^an authorized user saves a blocked time for ""([^""]+)"" Monday–Friday$")]
    public async Task SavesWeek(string resource) => await SaveAsync(resource, Week(driver), WeekEnd);

    [Then(@"^the booking of ""(\w+)"" is listed and the blocked time is saved only after confirmation$")]
    public async Task ListedThenConfirmed(string userName)
    {
        var conflict = Assert.Single(_result!.Conflicts);
        Assert.Equal((_booking!.Value, userName), (conflict.BookingId, conflict.User?.UserName));
        Assert.Empty(_result.Problems);
        Assert.Equal(0, await BlockedCountAsync());
        ExpectSaved(await SaveAsync(_input!, choices: new Dictionary<int, bool> { [conflict.BookingId] = false }));
        Assert.Equal(1, await BlockedCountAsync());
    }

    [Given(@"^""([^""]+)"" with (\d+) instances is booked once Wednesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BookedOnce(string resource, int instances, string start, string end)
    {
        await ResourceAsync(resource, instances);
        await BookedAsync("jdoe", resource, service.At(start, 2), service.At(end, 2));
    }

    [When(@"^a blocked time with (\d+) instance is saved for that day$")]
    public async Task SavedForDay(int instances) => await SaveAsync(_resource, driver.Day(2, 8), driver.Day(2, 18), instances: instances);

    [Then(@"^no booking is listed$")]
    public void NoneListed() => ExpectSaved();

    [Given(@"^the booking of ""(\w+)"" is kept$")]
    public async Task IsKept(string userName)
    {
        await ResourceAsync("Laser cutter");
        var booking = await BookedAsync(userName, "Laser cutter", driver.Day(2, 13), driver.Day(2, 14));
        _choices = new Dictionary<int, bool> { [booking] = false };
    }

    [When(@"^the blocked time is saved$")]
    public async Task IsSaved() => await SaveAsync("Laser cutter", Week(driver), WeekEnd, choices: _choices);

    [Then(@"^the blocked time and the booking keep their intervals$")]
    public async Task KeepIntervals()
    {
        ExpectSaved();
        var blocked = (await GetAsync(_blocked!.Value))!;
        Assert.Equal((Week(driver), (DateTime?)WeekEnd), (blocked.Start, blocked.End));
        var booking = (await BookingAsync(_booking!.Value)).Booking;
        Assert.Equal((driver.Day(2, 13), driver.Day(2, 14), false), (booking.Start, booking.End, booking.CancelledAt is not null));
    }

    // --- Only new conflicts ---

    [Given(@"^the booking of ""jdoe"" was kept for a blocked time$")]
    public Task WasKept() => KeptAsync();

    [When(@"^an authorized user changes only the reason of that blocked time, or saves another blocked time over the same booking$")]
    public async Task ChangesReasonOrAddsAnother()
    {
        var kept = _blocked!.Value;
        await SaveAsync(_input! with { Reason = "Waiting for parts" }, kept);
        await SaveAsync("Laser cutter", driver.Day(2, 8), driver.Day(2, 18), "Inspection");
    }

    [Then(@"^no booking is listed and the change is saved$")]
    public async Task NoneListedAndSaved()
    {
        Assert.All(_results.Skip(2), ExpectSaved);
        Assert.Equal("Waiting for parts", (await GetAsync(_results[1].Id!.Value))!.Reason);
        Assert.Equal(2, await BlockedCountAsync());
    }

    // --- Cancel conflicting bookings ---

    [Given(@"^the booking of ""(\w+)"" is listed$")]
    public async Task IsListed(string userName)
    {
        await HasBooked(userName, "Laser cutter", "13:00", "14:00");
        await SavesWeek("Laser cutter");
        Assert.Single(_result!.Conflicts);
    }

    [When(@"^the user chooses cancel and confirms$")]
    public async Task ChoosesCancel()
    {
        driver.Server.Emails.Sent.Clear();
        await SaveAsync(_input!, choices: new Dictionary<int, bool> { [_booking!.Value] = true });
    }

    [Then(@"^the blocked time is saved, the booking is cancelled by the acting user and ""(\w+)"" gets the cancellation email$")]
    public async Task CancelledByActor(string userName)
    {
        ExpectSaved();
        var booking = await BookingAsync(_booking!.Value);
        Assert.NotNull(booking.Booking.CancelledAt);
        Assert.Equal(Assistant, booking.CancelledBy?.UserName);
        Assert.Contains(driver.Server.Emails.Sent, m => m.To.Address == $"{userName}@example.org" && m.Type == EmailTypes.BookingCancelled);
    }

    [Given(@"^the list was shown with one booking$")]
    public Task ListShown() => IsListed("jdoe");

    [When(@"^""(\w+)"" books the resource in the period before the user confirms$")]
    public async Task BooksMeanwhile(string userName)
    {
        await BookedAsync(userName, "Laser cutter", driver.Day(3, 13), driver.Day(3, 14));
        await SaveAsync(_input!, choices: new Dictionary<int, bool> { [_result!.Conflicts.Single().BookingId] = false });
    }

    [Then(@"^nothing is saved and the list now contains both bookings$")]
    public async Task BothListed()
    {
        Assert.Equal(0, await BlockedCountAsync());
        Assert.Equal(["anna", "jdoe"], _result!.Conflicts.Select(c => c.User!.UserName).Order());
    }

    // --- Kept bookings ---

    [Given(@"^a kept booking of ""jdoe"" Wednesday 13:00–14:00 inside a blocked time$")]
    public Task KeptBooking() => KeptAsync();

    [Given(@"^the same booking$")]
    public Task SameBooking() => KeptAsync();

    private async Task ChangeBookingAsync(string actor, DateTime start, DateTime end, string? note)
    {
        await UserAsync(actor);
        var current = (await BookingAsync(_booking!.Value)).Booking;
        var request = new BookingRequest(current.UserId!, start, end, [new BookingRequestItem(driver.Resource("Laser cutter"), [])], note);
        _bookingResult = await driver.WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(driver.Principal(actor), current.Id, current.ChangedAt, request));
    }

    [When(@"^""(\w+)"" changes only its note$")]
    public Task ChangesNote(string actor) => ChangeBookingAsync(actor, driver.Day(2, 13), driver.Day(2, 14), "Bring your own material");

    [Then(@"^the change is saved$")]
    public async Task ChangeSaved()
    {
        Assert.True(_bookingResult!.Succeeded, string.Join(", ", _bookingResult.Problems));
        Assert.Equal("Bring your own material", (await BookingAsync(_booking!.Value)).Booking.Note);
    }

    [When(@"^""(\w+)"" moves it to Wednesday (\d\d:\d\d)–(\d\d:\d\d), still inside the blocked time$")]
    public Task Moves(string actor, string start, string end) => ChangeBookingAsync(actor, service.At(start, 2), service.At(end, 2), null);

    [Then(@"^the change is rejected with the blocked-time conflict$")]
    public void ChangeRejected() => ExpectBookingRejected();

    // --- Booking over a blocked time ---

    [Given(@"^""([^""]+)"" is blocked Monday (\d\d:\d\d)–Friday (\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task BlockedWeek(string resource, string start, string end, string reason) =>
        ExpectSaved(await SaveAsync(resource, service.At(start), service.At(end, 4), reason));

    [When(@"^""(\w+)"" books it Wednesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task BooksWednesday(string userName, string start, string end) => BookAsync(userName, _resource, service.At(start, 2), service.At(end, 2));

    [Then(@"^the booking is rejected with ""([^""]+)""$")]
    public void RejectedWith(string message)
    {
        Assert.False(_bookingResult!.Succeeded);
        service.AssertReported(_bookingResult.Problems, message);
    }

    /// <summary>The scenario continues the requirement's example: "Laser cutter" is blocked Monday 08:00–Friday 18:00 unless arranged otherwise.</summary>
    [When(@"^an administrator books ""([^""]+)"" for ""(\w+)"" Wednesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task AdministratorBooks(string resource, string userName, string start, string end)
    {
        if (_blocked is null)
        {
            await BlockedWeek(resource, "08:00", "18:00", "Out of order");
        }

        await BookAsync(userName, resource, service.At(start, 2), service.At(end, 2), "administrator");
    }

    // --- Change, end, delete ---

    [Given(@"^""([^""]+)"" is blocked since Monday (\d\d:\d\d) without end$")]
    public async Task BlockedSince(string resource, string start) => ExpectSaved(await SaveAsync(resource, service.At(start), null, "Broken nozzle"));

    [When(@"^an authorized user chooses ""end now"" Wednesday (\d\d:\d\d)$")]
    public async Task EndsNow(string time)
    {
        driver.Server.SetLocal(service.At(time, 2));
        _result = await driver.WithAsync<BlockedTimeService, BlockedTimeResult>(s => s.EndNowAsync(driver.Principal(Assistant), _blocked!.Value));
    }

    [Then(@"^the blocked time ends Wednesday (\d\d:\d\d) and ""([^""]+)"" is bookable from then on$")]
    public async Task EndedAndBookable(string time, string resource)
    {
        ExpectSaved();
        Assert.Equal(service.At(time, 2), (await GetAsync(_blocked!.Value))!.End);
        await BookAsync("jdoe", resource, driver.Day(2, 13), driver.Day(2, 14));
        BookingSaved();
    }

    [Given(@"^a blocked time Monday–Wednesday and a booking of ""(\w+)"" Thursday (\d\d:\d\d)–(\d\d:\d\d) on the same resource$")]
    public async Task BlockAndLaterBooking(string userName, string start, string end)
    {
        // The booking lies outside the default opening hours (12:00–18:00), so this resource is open all day.
        var schedule = new OpeningHoursSchedule { Name = "All day" };
        for (var day = DayOfWeek.Monday; day <= DayOfWeek.Friday; day++)
        {
            schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 0, EndMinute = 24 * 60 });
        }

        var scheduleId = await driver.CreateScheduleAsync(schedule);
        _resource = "Laser cutter";
        await driver.CreateResourceAsync(_resource, configure: r => r.DefaultScheduleId = scheduleId);
        await BookedAsync(userName, _resource, service.At(start, 3), service.At(end, 3));
        ExpectSaved(await SaveAsync(_resource, Week(driver), driver.Day(2, 18)));
    }

    [When(@"^the end is changed to Friday$")]
    public async Task EndToFriday() => await SaveAsync(_input! with { End = WeekEnd }, _blocked);

    [Then(@"^the booking of ""(\w+)"" is listed as conflicting$")]
    public async Task ListedAsConflicting(string userName)
    {
        var conflict = Assert.Single(_result!.Conflicts);
        Assert.Equal((_booking!.Value, userName), (conflict.BookingId, conflict.User?.UserName));
        Assert.Equal(driver.Day(2, 18), (await GetAsync(_blocked!.Value))!.End);
    }

    // --- Events ---

    [When(@"^""(\w+)"" blocks ""([^""]+)"" with reason ""([^""]+)""$")]
    public async Task Blocks(string actor, string resource, string reason) => ExpectSaved(await SaveAsync(resource, Week(driver), WeekEnd, reason, actor: actor));

    [Then(@"^the event log contains ""blocked time created"" naming ""(\w+)"", ""([^""]+)"" and ""([^""]+)""$")]
    public async Task LogCreated(string actor, string resource, string reason)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.Resources.BlockedTimeCreated);
        Assert.Contains(await service.EventLogAsync(), e => e.Contains("blocked") && e.Contains(reason) && e.Contains(actor) && e.Contains(resource));
        Assert.Equal(actor, entry.ActorName);
    }

    // --- Deleted resources and accounts ---

    [Given(@"^a blocked time for ""([^""]+)"" only$")]
    public async Task BlockedOnly(string resource)
    {
        await ResourceAsync("Laser cutter");
        ExpectSaved(await SaveAsync(resource, Week(driver), WeekEnd));
    }

    [When(@"^""([^""]+)"" is deleted$")]
    public async Task ResourceDeleted(string resource)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<EventService, ResourceResult>(s => s.DeleteResourceAsync(admin, driver.Resource(resource)));
        Assert.True(result.Succeeded);
    }

    [Then(@"^the blocked time no longer exists$")]
    public async Task NoLongerExists()
    {
        await using var db = await driver.DbAsync();
        Assert.False(await db.BlockedTimes.AnyAsync(b => b.Id == _blocked));
    }

    [Given(@"^""(\w+)"" created a blocked time$")]
    public async Task Created(string userName) => ExpectSaved(await SaveAsync("Laser cutter", Week(driver), WeekEnd, actor: userName));

    [When(@"^the account ""(\w+)"" is deleted$")]
    public async Task AccountDeleted(string userName)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, true));
        Assert.True(result.Succeeded);
    }

    [Then(@"^the blocked time remains and shows ""deleted user""$")]
    public async Task RemainsDeletedUser()
    {
        var blocked = await GetAsync(_blocked!.Value);
        Assert.NotNull(blocked);
        Assert.Null(blocked.CreatedBy);
    }

    // --- Event blocked times ---

    private async Task<int> EventBlockAsync()
    {
        await using var db = await driver.DbAsync();
        return await db.BlockedTimes.Where(b => b.EventId == _event).Select(b => b.Id).SingleAsync();
    }

    [Given(@"^the event ""([^""]+)"" occupies ""([^""]+)""$")]
    public async Task Occupies(string name, string resource)
    {
        await ResourceAsync(resource);
        _event = await driver.CreateEventAsync(name, resource, driver.Day(1, 13), driver.Day(1, 14));
    }

    [Given(@"^the same event$")]
    public Task SameEvent() => Occupies("Laser cutter introduction", "Laser cutter");

    [When(@"^an authorized user tries to change its blocked time through the blocked time functions$")]
    public async Task TriesToChange()
    {
        var id = await EventBlockAsync();
        await using (var db = await driver.DbAsync())
        {
            var blocked = await db.BlockedTimes.Include(b => b.Resources).SingleAsync(b => b.Id == id);
            await SaveAsync(new BlockedTimeInput(blocked.Resources.Select(r => r.ResourceId).ToList(), blocked.Start, blocked.End, blocked.Instances, "Other"), id);
        }

        _results.Add(await driver.WithAsync<BlockedTimeService, BlockedTimeResult>(s => s.EndNowAsync(driver.Principal(Assistant), id)));
        _results.Add(await driver.WithAsync<BlockedTimeService, BlockedTimeResult>(s => s.DeleteAsync(driver.Principal(Assistant), id)));
    }

    [Then(@"^the change is rejected with ""this blocked time belongs to an event""$")]
    public async Task BelongsToEvent()
    {
        Assert.Equal(3, _results.Count);
        Assert.All(_results, r => Assert.Contains(r.Problems, p => p.Code == BlockedTimeProblemCode.BelongsToEvent));
        await using var db = await driver.DbAsync();
        Assert.NotEqual("Other", await db.BlockedTimes.Where(b => b.EventId == _event).Select(b => b.Reason).SingleAsync());
    }

    [When(@"^the event is cancelled$")]
    public async Task EventCancelled()
    {
        _blocked = await EventBlockAsync();
        await driver.CancelEventAsync(_event!.Value, "Trainer ill");
    }

    [Then(@"^its blocked time no longer exists and no ""blocked time deleted"" entry is recorded$")]
    public async Task EventBlockGone()
    {
        await NoLongerExists();
        Assert.DoesNotContain(await service.EventEntriesAsync(), e => e.Type == EventTypes.Resources.BlockedTimeDeleted);
    }
}
