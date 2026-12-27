using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.Events;
using Slotter.OpeningHours;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Minimum number of participants through <see cref="EventService"/> and <see cref="EventRegistrationService"/>. Events run Friday
/// 14:00–17:00 with 10 places and registration for all signed-in users unless a step says otherwise, created by the administrator with
/// "assistant" (holds "Manage events" and "Book resources") responsible. "Monday" is today, 09:00; the default deadline of 2 days is Wednesday 14:00.
/// Registered participants are "user1", "user2" … and the users a step names.
/// </summary>
[Binding]
[Scope(Feature = "event-minimum-participants")]
public sealed class EventMinimumParticipantsSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Workshop = "3D printing workshop";
    private static readonly EventLead TwoDays = new(2, EventLeadUnit.Days);
    private int? _event;
    private EventResult? _result;

    // --- Helpers ---

    private DateTime Start => driver.Day(4, 14);

    private async Task<string> UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, userName == "assistant" ? [Permissions.ManageEvents, Permissions.BookResources] : [Permissions.BookResources], act: false);
        }

        return driver.User(userName).Id;
    }

    private async Task<EventInput> InputAsync(int? minimum = 4, EventLead? lead = null, int? places = 10, DateTime? start = null,
        IReadOnlyList<EventResourceInput>? resources = null)
    {
        var from = start ?? Start;
        return new EventInput(Workshop, null, from, from.AddHours(3), places, null, await UserAsync("assistant"), resources ?? [],
            new EventRegistrationInput(true, MinimumParticipants: minimum, MinimumLead: minimum is null ? null : lead ?? TwoDays));
    }

    private async Task<EventResult> SaveAsync(EventInput input, int? id = null)
    {
        var admin = await driver.AdministratorAsync();
        var changedAt = id is null ? (DateTime?)null : (await GetAsync(id.Value)).ChangedAt;
        _result = await driver.WithAsync<EventService, EventResult>(s => s.SaveAsync(admin, id, changedAt, input, null));
        if (_result.Succeeded)
        {
            _event = _result.Id;
        }

        return _result;
    }

    private async Task<EventSummary> GetAsync(int id) =>
        (await driver.WithAsync<EventService, EventSummary?>(async s => await s.GetAsync(await driver.AdministratorAsync(), id)))!;

    /// <summary>Creates the event and registers <paramref name="named"/> first, then "user1" … up to <paramref name="registered"/> participants.</summary>
    private async Task ArrangeAsync(EventInput input, int registered, params string[] named)
    {
        _event = await driver.CreateEventAsync(input);
        var users = named.Concat(Enumerable.Range(1, Math.Max(0, registered - named.Length)).Select(i => $"user{i}")).ToList();
        foreach (var user in users)
        {
            await UserAsync(user);
            await driver.RegisterAsync(user, _event.Value);
        }
    }

    private async Task<int> ResourceAsync(string name)
    {
        var hours = new OpeningHoursSchedule { Name = "Long day" };
        for (var day = DayOfWeek.Monday; day <= DayOfWeek.Friday; day++)
        {
            hours.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 7 * 60, EndMinute = 21 * 60 });
        }

        var schedule = await driver.CreateScheduleAsync(hours);
        return await driver.CreateResourceAsync(name, configure: r => r.DefaultScheduleId = schedule);
    }

    private void ExpectRejected(EventProblemCode code, string field)
    {
        Assert.NotNull(_result);
        Assert.False(_result.Succeeded, "The event was saved.");
        Assert.Contains(_result.Problems, p => p.Code == code && p.Field == field);
    }

    // --- Minimum participants setting ---

    [When(@"^an authorized user saves ""([^""]+)"" with registration on, (\d+) places, minimum (\d+) and deadline (\d+) days$")]
    public async Task SavesWithMinimum(string name, int places, int minimum, int days) =>
        await SaveAsync(await InputAsync(minimum, new EventLead(days, EventLeadUnit.Days), places) with { Name = name });

    [Then(@"^the event has minimum (\d+) and deadline (\d+) days before the start$")]
    public async Task HasMinimum(int minimum, int days)
    {
        Assert.True(_result!.Succeeded, string.Join(", ", _result.Problems.Select(p => p.Code)));
        var ev = await GetAsync(_event!.Value);
        Assert.Equal((minimum, new EventLead(days, EventLeadUnit.Days)), (ev.MinimumParticipants, ev.MinimumLead));
    }

    [When(@"^an event is saved with (\d+) places and minimum (\d+)$")]
    public async Task SavedWithPlaces(int places, int minimum) => await SaveAsync(await InputAsync(minimum, places: places));

    [Then(@"^the save is rejected with a message at the (minimum|deadline)$")]
    public void RejectedAt(string field)
    {
        if (field == "minimum")
        {
            ExpectRejected(EventProblemCode.MinimumOutOfRange, EventFields.Minimum);
        }
        else
        {
            Assert.NotNull(_result);
            Assert.False(_result.Succeeded, "The event was saved.");
            Assert.Contains(_result.Problems, p => p.Field == EventFields.MinimumLead
                && p.Code is EventProblemCode.DeadlineRequired or EventProblemCode.DeadlinePassed);
        }
    }

    [Given(@"^an event with (\d+) places and minimum (\d+)$")]
    public async Task EventWithPlaces(int places, int minimum) => await ArrangeAsync(await InputAsync(minimum, places: places), 0);

    [When(@"^an authorized user saves it with (\d+) places$")]
    public async Task SavesWithPlaces(int places) => await SaveAsync(await InputAsync(places: places), _event);

    [When(@"^an event is saved with minimum (\d+) and no deadline$")]
    public async Task SavedWithoutDeadline(int minimum) =>
        await SaveAsync(await InputAsync() with { Registration = new EventRegistrationInput(true, MinimumParticipants: minimum) });

    // --- Deadline not in the past ---

    [Given(@"^it is Monday (\d\d:\d\d)$")]
    public void ItIsMonday(string time) => driver.Server.SetLocal(service.At(time));

    [When(@"^an event Tuesday (\d\d:\d\d) is saved with minimum (\d+) and deadline (\d+) days$")]
    public async Task SavedTuesday(string time, int minimum, int days) =>
        await SaveAsync(await InputAsync(minimum, new EventLead(days, EventLeadUnit.Days), start: service.At(time, 1)));

    [Given(@"^an event with minimum (\d+) whose deadline has passed with (\d+) registered participants$")]
    public async Task DeadlinePassed(int minimum, int registered)
    {
        await ArrangeAsync(await InputAsync(minimum), registered);
        await DeadlineReachedAsync();
    }

    [When(@"^an authorized user renames the event$")]
    public async Task Renames()
    {
        var current = await GetAsync(_event!.Value);
        await SaveAsync(await InputAsync(current.MinimumParticipants, current.MinimumLead) with { Name = "3D printing basics" }, _event);
    }

    [Then(@"^the change is saved$")]
    public void ChangeSaved() => Assert.True(_result!.Succeeded, string.Join(", ", _result.Problems.Select(p => p.Code)));

    // --- Automatic cancellation ---

    [Given(@"^""([^""]+)"" uses ""([^""]+)"" with minimum (\d+), deadline (\d+) days and (\d+) registered participants$")]
    public async Task UsesWithMinimum(string name, string resource, int minimum, int days, int registered) =>
        await ArrangeAsync(await InputAsync(minimum, new EventLead(days, EventLeadUnit.Days),
            resources: [new EventResourceInput(await ResourceAsync(resource), EventResourceMode.Use, null)]) with { Name = name }, registered);

    [Given(@"^""(\w+)"" is registered for ""([^""]+)"" with minimum (\d+) and (\d+) registered participants$")]
    public async Task RegisteredFor(string userName, string name, int minimum, int registered) =>
        await ArrangeAsync(await InputAsync(minimum) with { Name = name }, registered, userName);

    [Given(@"^""([^""]+)"" with minimum (\d+) and (\d+) registered participants$")]
    public async Task WithMinimum(string name, int minimum, int registered) =>
        await ArrangeAsync(await InputAsync(minimum) with { Name = name }, registered);

    [Given(@"^""(\w+)"" is responsible for ""([^""]+)"" with minimum (\d+) and (\d+) registered participants$")]
    public async Task ResponsibleFor(string userName, string name, int minimum, int registered) =>
        await ArrangeAsync(await InputAsync(minimum) with { Name = name, ResponsibleUserId = await UserAsync(userName) }, registered);

    [Given(@"^the deadline of ""([^""]+)"" with minimum (\d+) passed with (\d+) registered participants$")]
    public async Task PassedWith(string name, int minimum, int registered)
    {
        await ArrangeAsync(await InputAsync(minimum) with { Name = name }, registered, "jdoe");
        await DeadlineReachedAsync();
    }

    [When(@"^the deadline is reached$")]
    public async Task DeadlineReachedAsync()
    {
        driver.Server.Emails.Sent.Clear();
        driver.Server.SetLocal(driver.Day(2, 14));
        await driver.WithAsync<EventService, int>(s => s.CancelBelowMinimumAsync());
    }

    [When(@"^""(\w+)"" cancels the registration$")]
    public async Task CancelsRegistration(string userName)
    {
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.CancelOwnAsync(driver.Principal(userName), _event!.Value));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        driver.Server.SetLocal(driver.Day(2, 14).AddMinutes(1));
        await driver.WithAsync<EventService, int>(s => s.CancelBelowMinimumAsync());
    }

    [Then(@"^the event shows ""cancelled: ([^""]+)"" and ""(\w+)"" can book ""([^""]+)"" in its period$")]
    public async Task CancelledAndFree(string reason, string userName, string resource)
    {
        var ev = await GetAsync(_event!.Value);
        Assert.Equal((EventStatus.Cancelled, reason), (ev.Status, ev.CancellationReason));
        await UserAsync(userName);
        var request = new BookingRequest(driver.User(userName).Id, Start, Start.AddHours(1), driver.Resource(resource), []);
        var booking = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request));
        Assert.True(booking.Succeeded, string.Join(", ", booking.Problems.Select(p => p.Code)));
    }

    [Then(@"^""(\w+)"" receives an email with ""([^""]+)""$")]
    public void EmailWith(string userName, string text)
    {
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == $"{userName}@example.org");
        Assert.Equal(EmailTypes.EventRegistrationEventCancelled, mail.Type);
        Assert.Contains(text, mail.TextBody);
    }

    [Then(@"^the event stays scheduled$")]
    public async Task StaysScheduled() => Assert.Equal(EventStatus.Scheduled, (await GetAsync(_event!.Value)).Status);

    [Then(@"^""(\w+)"" receives an email naming the event and ""([^""]+)""$")]
    public void EmailNamingEvent(string userName, string text)
    {
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == $"{userName}@example.org");
        Assert.Equal(EmailTypes.EventCancelled, mail.Type);
        Assert.Contains(Workshop, mail.TextBody);
        Assert.Contains(text, mail.TextBody);
    }

    [Then(@"^the event log contains ""event cancelled"" for ""([^""]+)"" marked as automatic$")]
    public async Task LoggedAutomatic(string name)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventLog.EventTypes.Resources.EventCancelledAutomatically);
        Assert.Equal((name, (string?)null), (entry.SubjectName, entry.ActorUserId));
        Assert.Contains(await service.EventLogAsync(), e => e.Contains(name) && e.Contains("cancelled", StringComparison.OrdinalIgnoreCase));
    }
}
