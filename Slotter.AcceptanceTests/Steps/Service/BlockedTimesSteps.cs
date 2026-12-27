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
/// Blocked times through <see cref="BlockedTimeService"/>. "an authorized user" is "assistant" with "Manage blocks", "Book for
/// others" and "View bookings"; other users hold "Book resources". Resources are open Monday–Friday 12:00–18:00. "Monday" is today
/// (09:00); "Monday–Friday" means Monday 08:00 to Friday 18:00.
/// </summary>
[Binding]
[Scope(Feature = "blocks")]
public sealed class BlockedTimesSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Assistant = "assistant";
    private string _resource = "Laser cutter";
    private int? _blocked;
    private BlockedTimeInput? _input;
    private BlockedTimeResult? _result;
    private readonly List<BlockedTimeResult> _results = [];
    private int? _booking;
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

    private async Task<BlockedTimeResult> SaveAsync(BlockedTimeInput input, int? id = null, string actor = Assistant)
    {
        await UserAsync(actor);
        _input = input;
        DateTime? changedAt = id is null ? null : await ChangedAtAsync(id.Value);
        _result = await driver.WithAsync<BlockedTimeService, BlockedTimeResult>(s => s.SaveAsync(driver.Principal(actor), id, changedAt, input));
        _results.Add(_result);
        if (_result.Succeeded)
        {
            _blocked = _result.Id;
        }

        return _result;
    }

    private async Task<BlockedTimeResult> SaveAsync(string resource, DateTime start, DateTime? end, string reason = "Out of order", int? instances = null,
        string actor = Assistant) =>
        await SaveAsync(new BlockedTimeInput([await ResourceAsync(resource)], start, end, instances, reason), null, actor);

    private async Task<List<int>> ConflictsAsync(int id) =>
        (await driver.WithAsync<BlockedTimeService, List<BlockedTimeConflict>?>(async s => await s.GetConflictsAsync(await driver.AdministratorAsync(), id)))!
        .Select(c => c.BookingId).ToList();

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
        var request = new BookingRequest(driver.User(userName).Id, start, end, driver.Resource(resource), []);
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
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private void ExpectBookingRejected()
    {
        Assert.False(_bookingResult!.Succeeded, "The booking was saved.");
        Assert.Contains(_bookingResult.Problems, p => p.Code is BookingProblemCode.Blocked or BookingProblemCode.BlockedOpenEnd);
    }

    /// <summary>"jdoe" booked Laser cutter Wednesday 13:00–14:00, then a Monday–Friday blocked time was saved over it.</summary>
    private async Task KeptAsync()
    {
        await ResourceAsync("Laser cutter");
        var booking = await BookedAsync("jdoe", "Laser cutter", driver.Day(2, 13), driver.Day(2, 14));
        ExpectSaved(await SaveAsync("Laser cutter", Week(driver), WeekEnd));
        Assert.Equal([booking], await ConflictsAsync(_blocked!.Value));
    }

    private async Task CancelFromBlockAsync()
    {
        driver.Server.Emails.Sent.Clear();
        _result = await driver.WithAsync<BlockedTimeService, BlockedTimeResult>(s =>
            s.CancelConflictingAsync(driver.Principal(Assistant), _blocked!.Value, _booking!.Value));
    }

    // --- Blocked time data ---

    [When(@"^an authorized user saves ""([^""]+)"" from Monday (\d\d:\d\d) to Friday (\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task SavesPeriod(string resource, string start, string end, string reason) =>
        await SaveAsync(resource, service.At(start), service.At(end, 4), reason);

    [Then(@"^a block exists for ""([^""]+)"" with that interval, all instances and reason ""([^""]+)""$")]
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

    [When(@"^a block is saved from Monday (\d\d:\d\d) to Monday (\d\d:\d\d)$")]
    public async Task SavedBackwards(string start, string end) => await SaveAsync("Laser cutter", service.At(start), service.At(end));

    [When(@"^a block is saved with an empty reason$")]
    public async Task SavedWithoutReason() => await SaveAsync("Laser cutter", Week(driver), WeekEnd, " ");

    [Then(@"^the save is rejected with a message at the (end|reason|instances)$")]
    public async Task RejectedAt(string field)
    {
        Assert.False(_result!.Succeeded);
        Assert.Contains(_result.Problems, p => field switch
        {
            "end" => p is { Code: BlockedTimeProblemCode.EndBeforeStart, Field: BlockedTimeFields.End },
            "reason" => p is { Code: BlockedTimeProblemCode.ReasonRequired, Field: BlockedTimeFields.Reason },
            _ => p is { Code: BlockedTimeProblemCode.InstanceRequired, Field: BlockedTimeFields.Instances },
        });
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
        Assert.DoesNotContain(page.Items, b => b.Resource == resource);
        Assert.Equal(1, await BlockedCountAsync());
    }

    // --- Instances ---

    [Given(@"^""([^""]+)"" with (\d+) instances and a block with (\d+) instance Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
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

    [When(@"^a block with (\d+) instances is saved for it$")]
    public async Task SavedWithInstances(int instances) => await SaveAsync(_resource, driver.Day(0, 8), driver.Day(0, 18), instances: instances);

    [Then(@"^the one instance is blocked$")]
    public async Task OneBlocked()
    {
        ExpectSaved();
        var notices = await driver.WithAsync<BookingService, List<BlockedTimeNotice>>(s =>
            s.GetBlockedTimesAsync([driver.Resource(_resource)], driver.Day(0, 0), driver.Day(1, 0)));
        // The booking page shows only blocked times of all instances.
        Assert.Single(notices);
        await BookAsync("jdoe", _resource, driver.Day(0, 13), driver.Day(0, 14));
        ExpectBookingRejected();
    }

    [Given(@"^""([^""]+)"" with (\d+) instances and two blocks with (\d+) instance each, both Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task TwoPartial(string resource, int instances, int blocked, string start, string end)
    {
        await ResourceAsync(resource, instances);
        ExpectSaved(await SaveAsync(resource, service.At(start), service.At(end), instances: blocked));
        ExpectSaved(await SaveAsync(resource, service.At(start), service.At(end), instances: blocked));
    }

    [Then(@"^the booking is rejected$")]
    public void BookingRejected() => ExpectBookingRejected();

    // --- Selected instances ---

    private Resource? _resourceResultInput;
    private ResourceResult? _resourceResult;

    private static string[] Names(string list) => [.. System.Text.RegularExpressions.Regex.Matches(list, @"""([^""]+)""").Select(m => m.Groups[1].Value)];

    private async Task<int> InstanceIdAsync(string resource, string instance)
    {
        await using var db = await driver.DbAsync();
        return await db.ResourceInstances.Where(i => i.ResourceId == driver.Resource(resource) && i.Name == instance).Select(i => i.Id).SingleAsync();
    }

    private async Task<BlockedTimeResult> SaveSelectedAsync(string resource, DateTime start, DateTime? end, string reason, params string[] instances)
    {
        var ids = new List<int>();
        foreach (var instance in instances)
        {
            ids.Add(await InstanceIdAsync(resource, instance));
        }

        return await SaveAsync(new BlockedTimeInput([driver.Resource(resource)], start, end, null, reason, ids));
    }

    /// <summary>The resource's instances are numbered "1" to "n" when it is created.</summary>
    [Given(@"^""([^""]+)"" with the instances ((?:""[^""]+""(?:, | and )?)+)$")]
    public async Task WithInstances(string resource, string list) => await ResourceAsync(resource, Names(list).Length);

    [Given(@"^""([^""]+)"" with the instances ((?:""[^""]+""(?:, | and )?)+) and two blocks of instance ""([^""]+)"", both Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task TwoBlocksOfInstance(string resource, string list, string instance, string start, string end)
    {
        await WithInstances(resource, list);
        ExpectSaved(await SaveSelectedAsync(resource, service.At(start), service.At(end), "Broken nozzle", instance));
        ExpectSaved(await SaveSelectedAsync(resource, service.At(start), service.At(end), "Firmware", instance));
    }

    [When(@"^an authorized user saves a block of instance ""([^""]+)"" of ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task SavesSelected(string instance, string resource, string start, string end, string reason) =>
        await SaveSelectedAsync(resource, service.At(start), service.At(end), reason, instance);

    [Then(@"^the block names instance ""([^""]+)"" of ""([^""]+)"" and (\d+) instances stay bookable$")]
    public async Task NamesInstance(string instance, string resource, int bookable)
    {
        ExpectSaved();
        var summary = (await GetAsync(_blocked!.Value))!;
        var selected = Assert.Single(summary.Selected);
        Assert.Equal((driver.Resource(resource), instance), (selected.ResourceId, selected.Name));
        await using var db = await driver.DbAsync();
        var block = await db.BlockedTimes.SingleAsync(b => b.Id == _blocked);
        var instances = await db.Resources.Where(r => r.Id == driver.Resource(resource)).Select(r => r.Instances).SingleAsync();
        Assert.Equal(bookable, instances - block.BlockedCount(driver.Resource(resource), instances));
    }

    [When(@"^a block with selected instances is saved for ""([^""]+)"" without selecting an instance$")]
    public async Task SavedWithoutInstance(string resource) =>
        await SaveAsync(new BlockedTimeInput([driver.Resource(resource)], driver.Day(0, 8), driver.Day(0, 18), null, "Broken nozzle", []));

    [Given(@"^a block of instance ""([^""]+)"" of ""([^""]+)"" (without end|that ended yesterday)$")]
    public async Task BlockOfInstance(string instance, string resource, string when)
    {
        await ResourceAsync(resource, 3);
        ExpectSaved(when == "without end"
            ? await SaveSelectedAsync(resource, driver.Day(0, 8), null, "Broken nozzle", instance)
            : await SaveSelectedAsync(resource, driver.Day(-1, 8), driver.Day(-1, 18), "Broken nozzle", instance));
    }

    [When(@"^an authorized user removes instance ""([^""]+)"" from ""([^""]+)""$")]
    public async Task RemovesInstance(string instance, string resource)
    {
        var loaded = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(resource))))!;
        loaded.NamedInstances.RemoveAll(i => i.Name == instance);
        loaded.Instances = loaded.NamedInstances.Count;
        _resourceResultInput = loaded;
        _resourceResult = await driver.WithAsync<ResourceService, ResourceResult>(async s => await s.SaveAsync(await driver.AdministratorAsync(), loaded));
    }

    [Then(@"^the save is rejected naming the block$")]
    public void RejectedNamingBlock()
    {
        var error = Assert.Single(_resourceResult!.Errors);
        Assert.Equal((ResourceIssueCodes.InstanceBlocked, "Broken nozzle"), (error.Code, error.Args[1]));
    }

    [Then(@"^the save succeeds and the ended block still names instance ""([^""]+)""$")]
    public async Task SavedEndedBlockKeepsName(string instance)
    {
        Assert.True(_resourceResult!.Succeeded, string.Join(", ", _resourceResult.Errors.Select(e => e.Code)));
        var resource = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(_resourceResultInput!.Id)))!;
        Assert.DoesNotContain(resource.NamedInstances, i => i.Name == instance);
        Assert.Equal(instance, Assert.Single((await GetAsync(_blocked!.Value))!.Selected).Name);
    }

    // --- Conflicting bookings ---

    [Given(@"^""(\w+)"" has booked ""([^""]+)"" Wednesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task HasBooked(string userName, string resource, string start, string end)
    {
        await ResourceAsync(resource);
        await BookedAsync(userName, resource, service.At(start, 2), service.At(end, 2));
    }

    [When(@"^an authorized user saves a block for ""([^""]+)"" Monday–Friday$")]
    public async Task SavesWeek(string resource) => await SaveAsync(resource, Week(driver), WeekEnd);

    [Then(@"^the block is saved and the booking of ""(\w+)"" conflicts with it$")]
    public async Task SavedWithConflict(string userName)
    {
        ExpectSaved();
        Assert.Equal(1, _result!.ConflictCount);
        Assert.Equal([_booking!.Value], await ConflictsAsync(_blocked!.Value));
        Assert.Equal(userName, (await BookingAsync(_booking.Value)).User?.UserName);
        Assert.Null((await BookingAsync(_booking.Value)).Booking.CancelledAt);
    }

    [Given(@"^""([^""]+)"" with (\d+) instances is booked once Wednesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BookedOnce(string resource, int instances, string start, string end)
    {
        await ResourceAsync(resource, instances);
        await BookedAsync("jdoe", resource, service.At(start, 2), service.At(end, 2));
    }

    [When(@"^a block with (\d+) instance is saved for that day$")]
    public async Task SavedForDay(int instances) => await SaveAsync(_resource, driver.Day(2, 8), driver.Day(2, 18), instances: instances);

    [Then(@"^no booking conflicts with the block$")]
    public async Task NoneConflicting()
    {
        ExpectSaved();
        Assert.Equal(0, _result!.ConflictCount);
        Assert.Empty(await ConflictsAsync(_blocked!.Value));
    }

    [When(@"^a block for ""([^""]+)"" Monday–Friday is saved$")]
    public async Task IsSaved(string resource) => await SaveAsync(resource, Week(driver), WeekEnd);

    [Then(@"^the block and the booking keep their intervals$")]
    public async Task KeepIntervals()
    {
        ExpectSaved();
        var blocked = (await GetAsync(_blocked!.Value))!;
        Assert.Equal((Week(driver), (DateTime?)WeekEnd), (blocked.Start, blocked.End));
        var booking = (await BookingAsync(_booking!.Value)).Booking;
        Assert.Equal((driver.Day(2, 13), driver.Day(2, 14), false), (booking.Start, booking.End, booking.CancelledAt is not null));
    }

    [Given(@"^""(\w+)"" has booked ""([^""]+)"" Wednesday (\d\d:\d\d)–(\d\d:\d\d) and ""([^""]+)"" is blocked Monday–Friday$")]
    public async Task BookedAndBlocked(string userName, string resource, string start, string end, string blocked)
    {
        await HasBooked(userName, resource, start, end);
        ExpectSaved(await SaveAsync(blocked, Week(driver), WeekEnd));
    }

    [When(@"^a second block for ""([^""]+)"" Wednesday is saved$")]
    public async Task SecondBlock(string resource) => await SaveAsync(resource, driver.Day(2, 8), driver.Day(2, 18), "Inspection");

    [Then(@"^the booking of ""(\w+)"" conflicts with both blocks$")]
    public async Task ConflictsWithBoth(string userName)
    {
        Assert.Equal(2, _results.Count);
        Assert.All(_results, ExpectSaved);
        foreach (var result in _results)
        {
            Assert.Equal([_booking!.Value], await ConflictsAsync(result.Id!.Value));
        }

        Assert.Equal(userName, (await BookingAsync(_booking!.Value)).User?.UserName);
    }

    // --- Cancel a conflicting booking ---

    [Given(@"^the booking of ""jdoe"" conflicts with a block$")]
    public Task ConflictsWithBlock() => KeptAsync();

    [When(@"^an authorized user cancels it from the block$")]
    public Task CancelsFromBlock() => CancelFromBlockAsync();

    [Then(@"^the booking is cancelled by the acting user and ""(\w+)"" gets the cancellation email$")]
    public async Task CancelledByActor(string userName)
    {
        ExpectSaved();
        var booking = await BookingAsync(_booking!.Value);
        Assert.NotNull(booking.Booking.CancelledAt);
        Assert.Equal(Assistant, booking.CancelledBy?.UserName);
        Assert.Contains(driver.Server.Emails.Sent, m => m.To.Address == $"{userName}@example.org" && m.Type == EmailTypes.BookingCancelled);
        Assert.Empty(await ConflictsAsync(_blocked!.Value));
    }

    [Given(@"^the booking of ""jdoe"" Wednesday 13:00–14:00 conflicts with a block Monday–Friday$")]
    public Task ConflictsWithWeekBlock() => KeptAsync();

    [When(@"^the end of the block is changed to Tuesday before the user cancels the booking from the block$")]
    public async Task EndToTuesdayThenCancel()
    {
        ExpectSaved(await SaveAsync(_input! with { End = driver.Day(1, 18) }, _blocked));
        await CancelFromBlockAsync();
    }

    [Then(@"^the cancellation is rejected and the booking is not cancelled$")]
    public async Task CancellationRejected()
    {
        Assert.Contains(_result!.Problems, p => p.Code == BlockedTimeProblemCode.NoLongerConflicting);
        Assert.Null((await BookingAsync(_booking!.Value)).Booking.CancelledAt);
        Assert.Empty(driver.Server.Emails.Sent);
    }

    // --- Conflicting bookings remain valid ---

    [Given(@"^a booking of ""jdoe"" Wednesday 13:00–14:00 that conflicts with a block$")]
    public Task KeptBooking() => KeptAsync();

    [Given(@"^the same booking$")]
    public Task SameBooking() => KeptAsync();

    private async Task ChangeBookingAsync(string actor, DateTime start, DateTime end, string? note)
    {
        await UserAsync(actor);
        var current = (await BookingAsync(_booking!.Value)).Booking;
        var request = new BookingRequest(current.UserId!, start, end, driver.Resource("Laser cutter"), [], note);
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

    [When(@"^""(\w+)"" moves it to Wednesday (\d\d:\d\d)–(\d\d:\d\d), still inside the block$")]
    public Task Moves(string actor, string start, string end) => ChangeBookingAsync(actor, service.At(start, 2), service.At(end, 2), null);

    [Then(@"^the change is rejected with the block conflict$")]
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

    [Then(@"^the block ends Wednesday (\d\d:\d\d) and ""([^""]+)"" is bookable from then on$")]
    public async Task EndedAndBookable(string time, string resource)
    {
        ExpectSaved();
        Assert.Equal(service.At(time, 2), (await GetAsync(_blocked!.Value))!.End);
        await BookAsync("jdoe", resource, driver.Day(2, 13), driver.Day(2, 14));
        BookingSaved();
    }

    [Given(@"^a block Monday–Wednesday and a booking of ""(\w+)"" Thursday (\d\d:\d\d)–(\d\d:\d\d) on the same resource$")]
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

    [Then(@"^the change is saved and the booking of ""(\w+)"" conflicts with the block$")]
    public async Task SavedAndConflicting(string userName)
    {
        ExpectSaved();
        Assert.Equal(WeekEnd, (await GetAsync(_blocked!.Value))!.End);
        Assert.Equal([_booking!.Value], await ConflictsAsync(_blocked.Value));
        Assert.Equal(userName, (await BookingAsync(_booking.Value)).User?.UserName);
    }

    [When(@"^an authorized user changes only the reason of that block$")]
    public async Task ChangesReason() => await SaveAsync(_input! with { Reason = "Waiting for parts" }, _blocked);

    [Then(@"^the change is saved and the booking of ""(\w+)"" still conflicts with the block$")]
    public async Task SavedAndStillConflicting(string userName)
    {
        ExpectSaved();
        Assert.Equal("Waiting for parts", (await GetAsync(_blocked!.Value))!.Reason);
        Assert.Equal([_booking!.Value], await ConflictsAsync(_blocked.Value));
        Assert.Equal(userName, (await BookingAsync(_booking.Value)).User?.UserName);
    }

    // --- Events ---

    [When(@"^""(\w+)"" blocks ""([^""]+)"" with reason ""([^""]+)""$")]
    public async Task Blocks(string actor, string resource, string reason) => ExpectSaved(await SaveAsync(resource, Week(driver), WeekEnd, reason, actor: actor));

    [Then(@"^the event log contains ""block created"" naming ""(\w+)"", ""([^""]+)"" and ""([^""]+)""$")]
    public async Task LogCreated(string actor, string resource, string reason)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.Resources.BlockedTimeCreated);
        Assert.Contains(await service.EventLogAsync(), e => e.Contains("blocked") && e.Contains(reason) && e.Contains(actor) && e.Contains(resource));
        Assert.Equal(actor, entry.ActorName);
    }

    // --- Deleted resources and accounts ---

    [Given(@"^a block for ""([^""]+)"" only$")]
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

    [Then(@"^the block no longer exists$")]
    public async Task NoLongerExists()
    {
        await using var db = await driver.DbAsync();
        Assert.False(await db.BlockedTimes.AnyAsync(b => b.Id == _blocked));
    }

    [Given(@"^""(\w+)"" created a block$")]
    public async Task Created(string userName) => ExpectSaved(await SaveAsync("Laser cutter", Week(driver), WeekEnd, actor: userName));

    [When(@"^the account ""(\w+)"" is deleted$")]
    public async Task AccountDeleted(string userName)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, true));
        Assert.True(result.Succeeded);
    }

    [Then(@"^the block remains and shows ""deleted user""$")]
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

    [When(@"^an authorized user tries to change its block through the block functions$")]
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

    [Then(@"^the change is rejected with ""this block belongs to an event""$")]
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

    [Then(@"^its block no longer exists and no ""block deleted"" entry is recorded$")]
    public async Task EventBlockGone()
    {
        await NoLongerExists();
        Assert.DoesNotContain(await service.EventEntriesAsync(), e => e.Type == EventTypes.Resources.BlockedTimeDeleted);
    }
}
