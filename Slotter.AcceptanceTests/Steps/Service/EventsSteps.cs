using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.Events;
using Slotter.Projects;
using Slotter.History;
using Slotter.OpeningHours;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Events through <see cref="EventService"/>. "an authorized user" and "admin" hold "Manage events"; "assistant" holds "Manage events"
/// and "Book resources" and is the default responsible user. Resources are open Monday–Friday 07:00–21:00. "Monday" is today.
/// </summary>
[Binding]
[Scope(Feature = "events")]
public sealed class EventsSteps(SlotterDriver driver, ServiceSteps service, ScenarioContext scenario)
{
    private const string Name = "Laser cutter introduction";
    private int? _event;
    private EventResult? _result;
    private BookingResult? _booking;
    private List<EventHistoryEntry>? _history;
    private bool _historyRequested;

    // --- Helpers ---

    private async Task<string> UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            string[] permissions = userName switch
            {
                "admin" => [Permissions.ManageEvents, Permissions.BookResources, Permissions.ManageResources],
                "assistant" => [Permissions.ManageEvents, Permissions.BookResources],
                _ => [Permissions.BookResources],
            };
            await driver.CreateUserAsync(userName, permissions, act: false);
        }

        return driver.User(userName).Id;
    }

    private async Task<int> ResourceAsync(string name, int instances = 1)
    {
        int schedule;
        try
        {
            schedule = driver.Schedule("Long day");
        }
        catch (InvalidOperationException)
        {
            var hours = new OpeningHoursSchedule { Name = "Long day" };
            for (var day = DayOfWeek.Monday; day <= DayOfWeek.Friday; day++)
            {
                hours.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 7 * 60, EndMinute = 21 * 60 });
            }

            schedule = await driver.CreateScheduleAsync(hours);
        }

        return await driver.CreateResourceAsync(name, configure: r => (r.DefaultScheduleId, r.Instances) = (schedule, instances));
    }

    private static EventResourceInput Use(int resource, int? instances = null) => new(resource, EventResourceMode.Use, instances);

    private static EventResourceInput Block(int resource, int? instances = null) => new(resource, EventResourceMode.Block, instances);

    private async Task<EventInput> InputAsync(DateTime start, DateTime end, string responsible = "assistant", string name = Name,
        IReadOnlyList<EventResourceInput>? resources = null, int? places = null) =>
        new(name, null, start, end, places, null, await UserAsync(responsible), resources ?? [Use(await ResourceAsync("Laser cutter"))]);

    private async Task<EventResult> SaveAsync(string actor, int? id, EventInput input, IReadOnlyDictionary<int, bool>? cancel = null,
        DateTime? changedAt = null)
    {
        await UserAsync(actor);
        if (id is not null && changedAt is null)
        {
            changedAt = (await GetAsync(id.Value))!.ChangedAt;
        }

        _result = await driver.WithAsync<EventService, EventResult>(s => s.SaveAsync(driver.Principal(actor), id, changedAt, input, cancel));
        if (_result.Succeeded)
        {
            _event = _result.Id;
        }

        return _result;
    }

    private async Task<EventSummary?> GetAsync(int id) =>
        await driver.WithAsync<EventService, EventSummary?>(async s => await s.GetAsync(await driver.AdministratorAsync(), id));

    private async Task<int> ArrangeAsync(EventInput input)
    {
        _event = await driver.CreateEventAsync(input);
        return _event.Value;
    }

    /// <summary>The event "Laser cutter introduction" Monday 09:45–11:15 using "Laser cutter", responsible "assistant", created by the administrator.</summary>
    private async Task<int> IntroductionAsync() => await ArrangeAsync(await InputAsync(service.At("09:45"), service.At("11:15")));

    private async Task<EventInput> CurrentInputAsync(int id)
    {
        var current = (await GetAsync(id))!;
        return new EventInput(current.Name, current.Description, current.Start, current.End, current.Places, current.Fee, current.Responsible?.Id,
            current.Resources.Select(r => new EventResourceInput(r.ResourceId, r.Mode, r.Instances)).ToList());
    }

    private async Task<EventResult> CancelAsync(string actor, int id, string? reason)
    {
        await UserAsync(actor);
        var current = (await GetAsync(id))!;
        _result = await driver.WithAsync<EventService, EventResult>(s => s.CancelAsync(driver.Principal(actor), id, current.ChangedAt, reason));
        return _result;
    }

    private void ExpectRejected(EventProblemCode code, string field)
    {
        Assert.NotNull(_result);
        Assert.False(_result.Succeeded, "The event was saved.");
        Assert.Contains(_result.Problems, p => p.Code == code && p.Field == field);
    }

    private void ExpectSaved() => Assert.True(_result!.Succeeded, string.Join(", ", _result.Problems.Select(p => p.Code)));

    private async Task<BookingResult> BookAsync(string userName, string resource, DateTime start, DateTime end)
    {
        await UserAsync(userName);
        var request = new BookingRequest(driver.User(userName).Id, start, end, driver.Resource(resource), []);
        return _booking = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request));
    }

    private async Task<List<EventHistoryEntry>> HistoryAsync() =>
        (await driver.WithAsync<EventService, List<EventHistoryEntry>?>(async s => await s.GetHistoryAsync(await driver.AdministratorAsync(), _event!.Value)))!;

    private async Task DeleteUserAsync(string userName)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, true));
        Assert.True(result.Succeeded);
    }

    // --- Event data ---

    [When(@"^an authorized user saves ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) with (\d+) places, responsible ""(\w+)"" and using ""([^""]+)""$")]
    public async Task SavesIntroduction(string name, string start, string end, int places, string responsible, string resource)
    {
        var input = await InputAsync(service.At(start), service.At(end), responsible, name, [Use(await ResourceAsync(resource))], places);
        await SaveAsync("admin", null, input);
    }

    [Then(@"^a scheduled event exists with these values$")]
    public async Task ScheduledExists()
    {
        ExpectSaved();
        var ev = (await GetAsync(_event!.Value))!;
        Assert.Equal((Name, service.At("09:45"), service.At("11:15"), (int?)5, "assistant", EventStatus.Scheduled, "admin"),
            (ev.Name, ev.Start, ev.End, ev.Places, ev.Responsible!.UserName, ev.Status, ev.CreatedBy!.UserName));
        var resource = Assert.Single(ev.Resources);
        Assert.Equal(("Laser cutter", EventResourceMode.Use), (resource.Name, resource.Mode));
    }

    [When(@"^an event is saved from (\w+) (\d\d:\d\d) to (\w+) (\d\d:\d\d)$")]
    public async Task SavedFromTo(string startDay, string start, string endDay, string end) =>
        await SaveAsync("admin", null, await InputAsync(service.At(start, ServiceSteps.Offset(startDay)), service.At(end, ServiceSteps.Offset(endDay))));

    [Then(@"^the save is rejected with a message at the (end|name|start|responsible user)$")]
    public void RejectedAt(string field)
    {
        switch (field)
        {
            case "end":
                ExpectRejected(EventProblemCode.EndBeforeStart, EventFields.End);
                break;
            case "name":
                ExpectRejected(EventProblemCode.NameRequired, EventFields.Name);
                break;
            case "start":
                ExpectRejected(EventProblemCode.StartInPast, EventFields.Start);
                break;
            default:
                Assert.Contains(_result!.Problems, p => p.Field == EventFields.Responsible);
                Assert.False(_result.Succeeded);
                break;
        }
    }

    [When(@"^an event is saved with an empty name$")]
    public async Task EmptyName() => await SaveAsync("admin", null, await InputAsync(service.At("13:00"), service.At("14:00"), name: ""));

    [Given(@"^it is Monday (\d\d:\d\d)$")]
    public void ItIs(string time) => driver.Server.SetLocal(service.At(time));

    [Given(@"^it is Monday (\d\d:\d\d) and an event runs Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task Running(string now, string start, string end)
    {
        await ArrangeAsync(await InputAsync(service.At(start), service.At(end)));
        driver.Server.SetLocal(service.At(now));
    }

    [When(@"^its places are changed to (\d+)$")]
    public async Task PlacesChanged(int places)
    {
        var input = await CurrentInputAsync(_event!.Value);
        await SaveAsync("admin", _event, input with { Places = places });
    }

    [Then(@"^the change is saved$")]
    public async Task ChangeSaved()
    {
        ExpectSaved();
        Assert.Equal(12, (await GetAsync(_event!.Value))!.Places);
    }

    [Given(@"^""([^""]+)"" has 30-minute slots and is open Monday 08:00–20:00 for the responsible user$")]
    public async Task SlotsAndOpen(string resource) => await ResourceAsync(resource);

    [When(@"^an authorized user saves an event using ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task SavesUsing(string resource, string start, string end) =>
        await SaveAsync("admin", null, await InputAsync(service.At(start), service.At(end), resources: [Use(await ResourceAsync(resource))]));

    [Then(@"^the event is saved with Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task SavedWith(string start, string end)
    {
        ExpectSaved();
        var ev = (await GetAsync(_event!.Value))!;
        Assert.Equal((service.At(start), service.At(end)), (ev.Start, ev.End));
    }

    [Given(@"^the account ""(\w+)"" is deactivated$")]
    public async Task Deactivated(string userName)
    {
        await UserAsync(userName);
        await driver.UpdateUserAsync(userName, u => u.IsDeactivated = true);
    }

    [When(@"^an event is saved with responsible ""(\w+)""$")]
    public async Task WithResponsible(string userName) =>
        await SaveAsync("admin", null, await InputAsync(service.At("13:00"), service.At("14:00"), userName, resources: []));

    // --- Resources ---

    [When(@"^an authorized user saves an event using all instances of ""([^""]+)"" and blocking 1 of 2 instances of ""([^""]+)""$")]
    public async Task UsesAndBlocks(string used, string blocked)
    {
        var resources = new[] { Use(await ResourceAsync(used)), Block(await ResourceAsync(blocked, 2), 1) };
        await SaveAsync("admin", null, await InputAsync(service.At("13:00"), service.At("14:00"), resources: resources));
    }

    [Then(@"^the event shows ""([^""]+)"" as used and ""([^""]+)"" as blocked with 1 of 2 instances$")]
    public async Task ShowsUsedAndBlocked(string used, string blocked)
    {
        ExpectSaved();
        var resources = (await GetAsync(_event!.Value))!.Resources;
        Assert.Contains(resources, r => r.Name == used && r.Mode == EventResourceMode.Use && r.Instances is null);
        Assert.Contains(resources, r => r.Name == blocked && r.Mode == EventResourceMode.Block && r.Instances == 1 && r.ResourceInstances == 2);
    }

    [When(@"^an authorized user saves an event using (all|\d+) instances? of ""([^""]+)"" and blocking (\d+) instances? of ""([^""]+)""$")]
    public async Task UsesAndBlocksParts(string used, string usedResource, int blocked, string blockedResource)
    {
        var resources = new[]
        {
            Use(driver.Resource(usedResource), used == "all" ? null : int.Parse(used, System.Globalization.CultureInfo.InvariantCulture)),
            Block(driver.Resource(blockedResource), blocked),
        };
        await SaveAsync("admin", null, await InputAsync(service.At("13:00"), service.At("14:00"), resources: resources));
    }

    [Then(@"^the event shows ""([^""]+)"" as used with (\d+) of (\d+) instances and as blocked with (\d+) of (\d+) instances$")]
    public async Task ShowsUsedAndBlockedParts(string resource, int used, int total, int blocked, int totalAgain)
    {
        ExpectSaved();
        var resources = (await GetAsync(_event!.Value))!.Resources.Where(r => r.Name == resource).ToList();
        Assert.Equal(total, totalAgain);
        Assert.Contains(resources, r => r.Mode == EventResourceMode.Use && r.Instances == used && r.ResourceInstances == total);
        Assert.Contains(resources, r => r.Mode == EventResourceMode.Block && r.Instances == blocked && r.ResourceInstances == total);
    }

    [Given(@"^a scheduled event uses all instances of ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task EventUsesAll(string resource, string start, string end) =>
        await ArrangeAsync(await InputAsync(service.At(start), service.At(end), resources: [Use(await ResourceAsync(resource))]));

    [When(@"^""(\w+)"" books ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task Books(string userName, string resource, string start, string end) =>
        await BookAsync(userName, resource, service.At(start), service.At(end));

    [Then(@"^the booking is rejected with the conflict naming the event$")]
    public void ConflictNamingEvent()
    {
        Assert.False(_booking!.Succeeded);
        Assert.Contains(_booking.Problems, p => p.Code == BookingProblemCode.UsedByEvent && p.Reason == Name);
    }

    [Given(@"^""([^""]+)"" with (\d+) instances$")]
    public async Task WithInstances(string resource, int instances) => await ResourceAsync(resource, instances);

    [When(@"^an event using (\d+) instances Monday (\d\d:\d\d)–(\d\d:\d\d) with responsible ""(\w+)"" is saved$")]
    public async Task UsingInstances(int instances, string start, string end, string responsible) =>
        await SaveAsync("admin", null, await InputAsync(service.At(start), service.At(end), responsible,
            resources: [Use(driver.Resource("Prusa MK4"), instances)]));

    [Then(@"^two bookings of ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) exist, each showing the event and no user$")]
    public async Task TwoBookings(string resource, string start, string end)
    {
        ExpectSaved();
        await using var db = await driver.DbAsync();
        var bookings = await db.Bookings.Where(b => b.CancelledAt == null).ToListAsync();
        Assert.Equal(2, bookings.Count);
        Assert.All(bookings, b =>
        {
            Assert.Equal(((string?)null, service.At(start), service.At(end), _event), (b.UserId, b.Start, b.End, b.EventId));
            Assert.Equal(driver.Resource(resource), b.ResourceId);
        });
    }

    [Given(@"^an event ""([^""]+)"" blocks all instances of ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task EventBlocks(string name, string resource, string start, string end) =>
        await ArrangeAsync(await InputAsync(service.At(start), service.At(end), name: name, resources: [Block(await ResourceAsync(resource))]));

    [Then(@"^the booking is rejected with ""([^""]+)""$")]
    public void BookingRejectedWith(string message)
    {
        Assert.False(_booking!.Succeeded);
        service.AssertReported(_booking.Problems, message);
    }

    [Given(@"^""([^""]+)"" is blocked Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task Blocked(string resource, string start, string end, string reason)
    {
        await ResourceAsync(resource);
        await driver.CreateBlockedTimeAsync([resource], service.At(start), service.At(end), reason);
    }

    [When(@"^an event using ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) is saved$")]
    public async Task EventUsingSaved(string resource, string start, string end) =>
        await SaveAsync("admin", null, await InputAsync(service.At(start), service.At(end), resources: [Use(await ResourceAsync(resource))]));

    [Then(@"^the save is rejected with ""([^""]+)""$")]
    public void SaveRejectedWith(string message)
    {
        Assert.False(_result!.Succeeded, "The event was saved.");
        service.AssertReported(_result.Problems, message);
    }

    [Given(@"^an event ""([^""]+)"" uses ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task EventUses(string name, string resource, string start, string end) =>
        await ArrangeAsync(await InputAsync(service.At(start), service.At(end), name: name, resources: [Use(await ResourceAsync(resource))]));

    [When(@"^an event ""([^""]+)"" blocking ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) is saved$")]
    public async Task EventBlockingSaved(string name, string resource, string start, string end) =>
        await SaveAsync("admin", null, await InputAsync(service.At(start), service.At(end), name: name, resources: [Block(driver.Resource(resource))]));

    [Then(@"^the save is rejected naming ""([^""]+)""$")]
    public void RejectedNaming(string name)
    {
        Assert.False(_result!.Succeeded, "The event was saved.");
        Assert.Contains(_result.Problems, p => p.Detail is { Code: BookingProblemCode.UsedByEvent } d && d.Reason == name);
    }

    // --- Conflicting bookings ---

    private int? _jdoeBooking;

    [Given(@"^""(\w+)"" has booked ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task HasBooked(string userName, string resource, string start, string end)
    {
        await ResourceAsync(resource);
        await UserAsync(userName);
        _jdoeBooking = await driver.BookAsync(userName, resource, service.At(start), service.At(end));
    }

    [When(@"^an authorized user saves an event using ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) and chooses cancel$")]
    public async Task SavesAndCancels(string resource, string start, string end)
    {
        var input = await InputAsync(service.At(start), service.At(end), resources: [Use(driver.Resource(resource))]);
        var first = await SaveAsync("admin", null, input);
        var conflict = Assert.Single(first.Conflicts);
        Assert.Equal(_jdoeBooking, conflict.BookingId);
        await SaveAsync("admin", null, input, new Dictionary<int, bool> { [conflict.BookingId] = true });
    }

    [Then(@"^the event is saved, the booking is cancelled and ""(\w+)"" gets the cancellation email naming ""([^""]+)""$")]
    public async Task SavedCancelledEmailed(string userName, string name)
    {
        ExpectSaved();
        await using var db = await driver.DbAsync();
        Assert.NotNull((await db.Bookings.SingleAsync(b => b.Id == _jdoeBooking)).CancelledAt);
        Assert.Contains(driver.Server.Emails.Sent, m => m.To.Address == $"{userName}@example.org" && m.Type == EmailTypes.BookingCancelled && m.TextBody.Contains(name));
    }

    private EventInput? _listedInput;

    /// <summary>"jdoe" booked "Laser cutter" Monday 10:00–11:00; saving an event using it Monday 09:45–11:15 listed that booking.</summary>
    [Given(@"^the list was shown with one booking$")]
    public async Task ListShown()
    {
        await HasBooked("jdoe", "Laser cutter", "10:00", "11:00");
        _listedInput = await InputAsync(service.At("09:45"), service.At("11:15"), resources: [Use(driver.Resource("Laser cutter"))]);
        Assert.Equal([_jdoeBooking!.Value], (await SaveAsync("admin", null, _listedInput)).Conflicts.Select(c => c.BookingId));
    }

    [When(@"^""(\w+)"" books the resource in the event's period before the user confirms$")]
    public async Task BooksBeforeConfirming(string userName)
    {
        await UserAsync(userName);
        await driver.BookAsync(userName, "Laser cutter", service.At("11:00"), service.At("12:00"));
        await SaveAsync("admin", null, _listedInput!, new Dictionary<int, bool> { [_jdoeBooking!.Value] = true });
    }

    [Then(@"^nothing is saved and the list now contains both bookings$")]
    public async Task BothListed()
    {
        Assert.False(_result!.Succeeded);
        Assert.Equal(["anna", "jdoe"], _result.Conflicts.Select(c => c.User!.UserName).Order());
        await using var db = await driver.DbAsync();
        Assert.False(await db.Events.AnyAsync());
        Assert.Null((await db.Bookings.SingleAsync(b => b.Id == _jdoeBooking)).CancelledAt);
    }

    // --- Change ---

    [Given(@"^an event Monday (\d\d:\d\d)–(\d\d:\d\d) for ""([^""]+)""$")]
    public async Task EventFor(string start, string end, string resource) =>
        await ArrangeAsync(await InputAsync(service.At(start), service.At(end), resources: [Use(await ResourceAsync(resource))]));

    private async Task TryMoveAsync(string actor, string start, string end)
    {
        var input = await CurrentInputAsync(_event!.Value);
        await SaveAsync(actor, _event, input with { Start = service.At(start, 1), End = service.At(end, 1) });
    }

    [When(@"^an authorized user tries to move it to Tuesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task TriesToMove(string start, string end) => TryMoveAsync("admin", start, end);

    [Given(@"^an event Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task EventMonday(string start, string end) => await ArrangeAsync(await InputAsync(service.At(start), service.At(end)));

    [When(@"^an authorized user tries to change its end to (\d\d:\d\d)$")]
    public async Task TriesToChangeEnd(string end)
    {
        var input = await CurrentInputAsync(_event!.Value);
        await SaveAsync("admin", _event, input with { End = service.At(end) });
    }

    [Given(@"^an event that ended yesterday$")]
    public async Task EndedYesterday() => await ArrangeAsync(await InputAsync(service.At("13:00", -3), service.At("14:00", -3)));

    [When(@"^an authorized user tries to change it$")]
    public async Task TriesToChange()
    {
        var input = await CurrentInputAsync(_event!.Value);
        await SaveAsync("admin", _event, input with { Name = "Renamed" });
    }

    [Then(@"^the change is rejected with ""([^""]+)""$")]
    public void ChangeRejected(string message)
    {
        Assert.False(_result!.Succeeded, "The change was saved.");
        service.AssertReported(_result.Problems, message);
    }

    [Then(@"^the change is rejected and the event keeps its date$")]
    public async Task RejectedKeepsDate()
    {
        Assert.Equal(EventProblemCode.PeriodFixed, Assert.Single(_result!.Problems).Code);
        var current = (await GetAsync(_event!.Value))!;
        Assert.Equal((service.At("09:45"), service.At("11:15")), (current.Start, current.End));
    }

    [Given(@"^two authorized users open the same event$")]
    public async Task TwoOpen()
    {
        await IntroductionAsync();
        await UserAsync("admin");
        await UserAsync("assistant");
        _opened = (await GetAsync(_event!.Value))!.ChangedAt;
    }

    private DateTime? _opened;

    [When(@"^both save a change one after the other$")]
    public async Task BothSave()
    {
        var input = await CurrentInputAsync(_event!.Value);
        // The test clock stands still; time passes between opening and saving.
        driver.Server.SetLocal(driver.Day(0, 9, 1));
        await SaveAsync("admin", _event, input with { Name = "First" }, changedAt: _opened);
        ExpectSaved();
        await SaveAsync("assistant", _event, input with { Name = "Second" }, changedAt: _opened);
    }

    [Then(@"^the second change is rejected with ""([^""]+)""$")]
    public async Task SecondRejected(string message)
    {
        ChangeRejected(message);
        Assert.Equal("First", (await GetAsync(_event!.Value))!.Name);
    }

    // --- Cancel and delete ---

    [Given(@"^a scheduled event using ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task ScheduledUsing(string resource, string start, string end) =>
        await ArrangeAsync(await InputAsync(service.At(start), service.At(end), resources: [Use(await ResourceAsync(resource))]));

    [When(@"^an authorized user cancels it with reason ""([^""]+)""$")]
    public async Task CancelsIt(string reason)
    {
        await CancelAsync("admin", _event!.Value, reason);
        ExpectSaved();
    }

    [Then(@"^the event shows ""cancelled: ([^""]+)"" and ""(\w+)"" can book ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task CancelledAndFree(string reason, string userName, string resource, string start, string end)
    {
        var ev = (await GetAsync(_event!.Value))!;
        Assert.Equal((EventStatus.Cancelled, reason), (ev.Status, ev.CancellationReason));
        var booking = await BookAsync(userName, resource, service.At(start), service.At(end));
        Assert.True(booking.Succeeded, string.Join(", ", booking.Problems.Select(p => p.Code)));
    }

    [When(@"^an event is cancelled with an empty reason$")]
    public async Task EmptyReason() => await CancelAsync("admin", await IntroductionAsync(), "");

    [Then(@"^the cancellation is rejected with a message at the reason$")]
    public void ReasonRejected() => ExpectRejected(EventProblemCode.ReasonRequired, EventFields.Reason);

    [Given(@"^a scheduled event next Monday$")]
    public async Task NextMonday() => await ArrangeAsync(await InputAsync(service.At("09:45", 7), service.At("11:15", 7)));

    private async Task DeleteAsync() =>
        _result = await driver.WithAsync<EventService, EventResult>(async s => await s.DeleteAsync(driver.Principal("admin"), _event!.Value));

    [When(@"^an authorized user tries to delete it$")]
    public async Task TriesToDelete()
    {
        await UserAsync("admin");
        await DeleteAsync();
    }

    [Then(@"^the deletion is rejected with ""([^""]+)""$")]
    public void DeletionRejected(string message) => ChangeRejected(message);

    [Given(@"^a cancelled event$")]
    public async Task CancelledEvent()
    {
        await IntroductionAsync();
        await driver.CancelEventAsync(_event!.Value, "Trainer ill");
    }

    [When(@"^an authorized user deletes it and confirms$")]
    public async Task DeletesIt()
    {
        await UserAsync("admin");
        await DeleteAsync();
        ExpectSaved();
    }

    [Then(@"^the event no longer exists$")]
    public async Task NoLongerExists() => Assert.Null(await GetAsync(_event!.Value));

    // --- Emails ---

    [When(@"^""(\w+)"" creates an event with responsible ""(\w+)""$")]
    public async Task Creates(string actor, string responsible)
    {
        await UserAsync(actor);
        await SaveAsync(actor, null, await InputAsync(service.At("09:45"), service.At("11:15"), responsible));
        ExpectSaved();
    }

    [Then(@"^""(\w+)"" receives an email naming the event, the period and ""(\w+)""$")]
    public void EmailNamingPeriod(string userName, string actor)
    {
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == $"{userName}@example.org");
        Assert.Contains(Name, mail.TextBody);
        Assert.Contains(actor, mail.TextBody);
        var period = ServiceSteps.InEnglish(() => BookingFormat.Interval(service.At("09:45"), service.At("11:15")));
        Assert.Contains(period, mail.TextBody);
    }

    [Then(@"^no email is sent$")]
    public void NoEmail() => Assert.Empty(driver.Server.Emails.Sent);

    [When(@"^""(\w+)"" cancels the event of ""(\w+)"" with reason ""([^""]+)""$")]
    public async Task CancelsEventOf(string actor, string responsible, string reason)
    {
        await IntroductionAsync();
        driver.Server.Emails.Sent.Clear();
        await CancelAsync(actor, _event!.Value, reason);
        ExpectSaved();
    }

    [Then(@"^""(\w+)"" receives an email naming the event and ""([^""]+)""$")]
    public void EmailNamingReason(string userName, string reason)
    {
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == $"{userName}@example.org");
        Assert.Contains(Name, mail.TextBody);
        Assert.Contains(reason, mail.TextBody);
    }

    // --- Event log ---

    [When(@"^""(\w+)"" cancels ""([^""]+)"" with reason ""([^""]+)""$")]
    public async Task CancelsNamed(string actor, string name, string reason)
    {
        await ArrangeAsync(await InputAsync(service.At("09:45"), service.At("11:15"), name: name));
        await CancelAsync(actor, _event!.Value, reason);
        ExpectSaved();
    }

    [Then(@"^the event log contains ""event cancelled"" naming ""(\w+)"", ""([^""]+)"" and ""([^""]+)""$")]
    public async Task LogCancelled(string actor, string name, string reason) =>
        Assert.Contains(await service.EventLogAsync(), e => e.Contains("cancelled") && e.Contains(actor) && e.Contains(name) && e.Contains(reason));

    [When(@"^""(\w+)"" changes the responsible user from ""(\w+)"" to ""(\w+)""$")]
    public async Task ChangesResponsible(string actor, string from, string to)
    {
        await ArrangeAsync(await InputAsync(service.At("09:45"), service.At("11:15"), from));
        var input = await CurrentInputAsync(_event!.Value);
        await SaveAsync(actor, _event, input with { ResponsibleUserId = await UserAsync(to) });
        ExpectSaved();
    }

    [Then(@"^the event log contains ""event changed"" listing ""Responsible"" without the user names$")]
    public async Task LogResponsible()
    {
        var entry = Assert.Single(await service.EventLogAsync(), e => e.Contains("changed") && e.Contains(Name));
        var text = entry.Split(" | ")[0];
        Assert.Contains("Responsible", text);
        Assert.DoesNotContain("assistant", text);
        Assert.DoesNotContain("jdoe", text);
    }

    // --- Deleted resources and accounts ---

    private async Task DeleteResourceAsync(string actor, string resource)
    {
        var admin = await driver.AdministratorAsync();
        if (actor != SlotterDriver.AdminName)
        {
            await UserAsync(actor);
            admin = driver.Principal(actor);
        }
        var result = await driver.WithAsync<EventService, ResourceResult>(s => s.DeleteResourceAsync(admin, driver.Resource(resource)));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
    }

    [Given(@"^an event for ""([^""]+)"" and ""([^""]+)""$")]
    public async Task EventForTwo(string first, string second) =>
        await ArrangeAsync(await InputAsync(service.At("09:45"), service.At("11:15"),
            resources: [Use(await ResourceAsync(first)), Use(await ResourceAsync(second))]));

    [When(@"^""([^""]+)"" is deleted$")]
    public Task ResourceDeleted(string resource) => DeleteResourceAsync("setup-admin", resource);

    [Then(@"^the event remains with ""([^""]+)"" only$")]
    public async Task RemainsWith(string resource) =>
        Assert.Equal([resource], (await GetAsync(_event!.Value))!.Resources.Select(r => r.Name));

    [Given(@"^""(\w+)"" is responsible for an event$")]
    public async Task IsResponsible(string userName) =>
        await ArrangeAsync(await InputAsync(service.At("09:45"), service.At("11:15"), userName));

    [When(@"^the account ""(\w+)"" is deleted$")]
    public Task AccountDeleted(string userName) => DeleteUserAsync(userName);

    [Then(@"^the event remains and shows ""deleted user"" as responsible$")]
    public async Task ShowsDeletedUser()
    {
        var ev = await GetAsync(_event!.Value);
        Assert.NotNull(ev);
        Assert.Null(ev.Responsible);
    }

    [Given(@"^the history of an event has a change of the responsible user from ""(\w+)"" to ""(\w+)""$")]
    public async Task ResponsibleChanged(string from, string to)
    {
        await ArrangeAsync(await InputAsync(service.At("09:45"), service.At("11:15"), from));
        var input = await CurrentInputAsync(_event!.Value);
        await SaveAsync("admin", _event, input with { ResponsibleUserId = await UserAsync(to) });
        ExpectSaved();
    }

    [Then(@"^the history entry shows the change from ""deleted user"" to ""(\w+)""$")]
    public async Task HistoryDeletedUser(string to)
    {
        var field = (await HistoryAsync()).Where(h => h.Kind == EventChangeKind.Changed).SelectMany(h => h.Fields).Single(f => f.Field == EventHistory.Responsible);
        Assert.Equal([""], field.Before);
        Assert.Equal([to], field.After);
    }

    // --- History ---

    [Given(@"^the event ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) created by ""(\w+)""$")]
    public async Task CreatedBy(string name, string start, string end, string actor)
    {
        await SaveAsync(actor, null, await InputAsync(service.At(start), service.At(end), name: name));
        ExpectSaved();
    }

    [Given(@"^the event ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task NamedEvent(string name, string start, string end) =>
        await ArrangeAsync(await InputAsync(service.At(start), service.At(end), name: name));

    [Given(@"^the event ""([^""]+)"" created by ""(\w+)""$")]
    public Task CreatedByAt(string name, string actor) => CreatedBy(name, "09:45", "11:15", actor);

    [When(@"^""(\w+)"" tries to move it to Tuesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task ActorTriesToMove(string actor, string start, string end) => TryMoveAsync(actor, start, end);

    [When(@"^""(\w+)"" renames it to ""([^""]+)""$")]
    public async Task Renames(string actor, string name)
    {
        var input = await CurrentInputAsync(_event!.Value);
        await SaveAsync(actor, _event, input with { Name = name });
        ExpectSaved();
    }

    [Then(@"^the event has a history entry ""changed"" by ""(\w+)"" with field name, old value ""([^""]+)"" and new value ""([^""]+)"", after the entry ""created"" by ""(\w+)""$")]
    public async Task NameHistory(string actor, string before, string after, string creator)
    {
        var history = await HistoryAsync();
        Assert.Equal([EventChangeKind.Changed, EventChangeKind.Created], history.Select(h => h.Kind));
        Assert.Equal((actor, creator), (history[0].Actor!.UserName, history[1].Actor!.UserName));
        var field = Assert.Single(history[0].Fields);
        Assert.Equal(EventHistory.Name, field.Field);
        Assert.Equal([before], field.Before);
        Assert.Equal([after], field.After);
    }

    [When(@"^""(\w+)"" cancels the event with reason ""([^""]+)""$")]
    public async Task CancelsTheEvent(string actor, string reason)
    {
        await IntroductionAsync();
        await CancelAsync(actor, _event!.Value, reason);
        ExpectSaved();
    }

    [Then(@"^the event has a history entry ""cancelled"" by ""(\w+)"" with reason ""([^""]+)""$")]
    public async Task CancelledHistory(string actor, string reason)
    {
        var entry = (await HistoryAsync()).First();
        Assert.Equal((EventChangeKind.Cancelled, actor), (entry.Kind, entry.Actor!.UserName));
        Assert.Contains(entry.Fields, f => f.Field == EventHistory.Reason && f.After.SequenceEqual([reason]));
    }

    [Given(@"^the event uses ""([^""]+)"" and blocks ""([^""]+)""$")]
    public async Task UsesAndBlocksArranged(string used, string blocked) =>
        await ArrangeAsync(await InputAsync(service.At("09:45"), service.At("11:15"),
            resources: [Use(await ResourceAsync(used)), Block(await ResourceAsync(blocked))]));

    [When(@"^""(\w+)"" deletes ""([^""]+)""$")]
    public Task ActorDeletesResource(string actor, string resource) => DeleteResourceAsync(actor, resource);

    [Then(@"^the event has a history entry ""changed"" by ""(\w+)"" with field resources, old value both resources and new value ""([^""]+)""$")]
    public async Task ResourcesHistory(string actor, string remaining)
    {
        var entry = (await HistoryAsync()).First();
        Assert.Equal((EventChangeKind.Changed, actor), (entry.Kind, entry.Actor!.UserName));
        var field = Assert.Single(entry.Fields);
        Assert.Equal(EventHistory.Resources, field.Field);
        Assert.Equal(2, field.Before.Count);
        var line = Assert.Single(field.After);
        Assert.EndsWith($":{remaining}", line);
    }

    [When(@"^""(\w+)"" adds the required checkbox question ""([^""]+)""$")]
    public async Task AddsQuestion(string actor, string label)
    {
        await IntroductionAsync();
        var input = await CurrentInputAsync(_event!.Value);
        var registration = new EventRegistrationInput(true, Questions: [new EventQuestionInput(label, BookingAttributeType.Checkbox, true)]);
        await SaveAsync(actor, _event, input with { Registration = registration });
        ExpectSaved();
        // Turning registration on is a change of its own; compare the questions only.
    }

    [Then(@"^the event has a history entry ""changed"" with field questions and the new line ""([^""]+)""$")]
    public async Task QuestionHistory(string line)
    {
        var entry = (await HistoryAsync()).First();
        Assert.Equal(EventChangeKind.Changed, entry.Kind);
        var field = Assert.Single(entry.Fields, f => f.Field == EventHistory.Questions);
        Assert.Equal([line], field.After);
    }

    [When(@"^the user saves the event form without changing a field$")]
    public async Task SavesUnchanged()
    {
        await IntroductionAsync();
        await SaveAsync("admin", _event, await CurrentInputAsync(_event!.Value));
        ExpectSaved();
    }

    // --- Projects ---

    private int? _project;

    [Given(@"^""(\w+)"" is a member of ""([^""]+)""$")]
    public async Task ProjectMember(string userName, string project)
    {
        var admin = await driver.AdministratorAsync();
        var input = new ProjectInput(project, null, await driver.AdminIdAsync(), [await UserAsync(userName)], 500m, DateOnly.FromDateTime(driver.Day(0, 0)),
            DateOnly.FromDateTime(driver.Day(365, 0)), false);
        var result = await driver.WithAsync<ProjectService, ProjectResult>(s => s.CreateAsync(admin, input));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        _project = result.Id;
    }

    [When(@"^an event with responsible ""(\w+)"" is saved on ""([^""]+)""$")]
    public async Task SavedOnProject(string responsible, string project)
    {
        var input = await InputAsync(service.At("13:00", 1), service.At("14:00", 1), responsible);
        await SaveAsync("admin", null, input with { ProjectId = _project });
        ExpectSaved();
    }

    [Then(@"^the event is on ""([^""]+)""$")]
    public async Task EventOnProject(string project)
    {
        var ev = (await GetAsync(_event!.Value))!;
        Assert.Equal((_project, project), (ev.ProjectId, ev.ProjectName));
    }

    [Given(@"^the event is on ""([^""]+)""$")]
    public async Task EventIsOnProject(string project)
    {
        await ProjectMember("assistant", project);
        await SavedOnProject("assistant", project);
    }

    [When(@"^""(\w+)"" removes the project$")]
    public async Task RemovesProject(string actor)
    {
        await SaveAsync(actor, _event, await CurrentInputAsync(_event!.Value));
        ExpectSaved();
    }

    [Then(@"^the event has a history entry ""changed"" by ""(\w+)"" with field project, old value ""([^""]+)"" and no new value$")]
    public async Task ProjectHistory(string actor, string project)
    {
        var entry = (await HistoryAsync()).First();
        Assert.Equal((EventChangeKind.Changed, actor), (entry.Kind, entry.Actor!.UserName));
        var field = Assert.Single(entry.Fields);
        Assert.Equal(EventHistory.Project, field.Field);
        Assert.Equal([project], field.Before);
        Assert.Empty(field.After);
    }

    [Then(@"^no history entry is added$")]
    public async Task NoEntryAdded() => Assert.Equal([EventChangeKind.Created], (await HistoryAsync()).Select(h => h.Kind));

    [Given(@"^the event has a history entry ""changed"" by ""(\w+)""$")]
    public async Task ChangedBy(string actor)
    {
        await IntroductionAsync();
        var input = await CurrentInputAsync(_event!.Value);
        await SaveAsync(actor, _event, input with { Name = "Renamed" });
        ExpectSaved();
    }

    [Then(@"^the entry remains without user$")]
    public async Task WithoutUser()
    {
        var entry = (await HistoryAsync()).First();
        Assert.Equal(EventChangeKind.Changed, entry.Kind);
        Assert.Null(entry.Actor);
    }

    [When(@"^a user without ""Manage events"" requests the history of an event$")]
    public async Task WithoutPermission()
    {
        await IntroductionAsync();
        await driver.CreateUserAsync("jdoe", [.. Permissions.All.Where(p => p != Permissions.ManageEvents)], act: false);
        _history = await driver.WithAsync<EventService, List<EventHistoryEntry>?>(s => s.GetHistoryAsync(driver.Principal("jdoe"), _event!.Value));
        _historyRequested = true;
    }

    [Then(@"^nothing is returned$")]
    public void NothingReturned()
    {
        Assert.True(_historyRequested);
        Assert.Null(_history);
    }
}
