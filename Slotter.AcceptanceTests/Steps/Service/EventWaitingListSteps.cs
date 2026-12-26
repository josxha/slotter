using System.Globalization;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.Events;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Waiting lists through <see cref="EventRegistrationService"/>. Events are created by the administrator, Monday 13:00–14:00
/// unless a step names another time, with "assistant" (holds "Manage events") responsible. "Monday" is today, 09:00.
/// A "full event" has one place, taken by "user1".
/// </summary>
[Binding]
[Scope(Feature = "event-waiting-list")]
public sealed class EventWaitingListSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Introduction = "Laser cutter introduction";
    private int? _event;
    private RegistrationResult? _result;

    // --- Helpers ---

    private async Task<string> UserAsync(string userName, params string[] permissions)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, userName == "assistant" ? [Permissions.ManageEvents]
                : permissions.Length == 0 ? [Permissions.BookResources] : permissions, act: false);
        }

        return driver.User(userName).Id;
    }

    private async Task<EventInput> InputAsync(int places, DateTime? start = null, DateTime? end = null, decimal? fee = null,
        EventRegistrationInput? registration = null) =>
        new(Introduction, null, start ?? driver.Day(0, 13), end ?? driver.Day(0, 14), places, fee, await UserAsync("assistant"), [],
            registration ?? new EventRegistrationInput(true));

    private async Task EventAsync(EventInput input, int registrations, IReadOnlyDictionary<string, string?>? answers = null)
    {
        _event = await driver.CreateEventAsync(input);
        for (var i = 1; i <= registrations; i++)
        {
            await UserAsync($"user{i}");
            var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
                s.RegisterAsync(driver.Principal($"user{i}"), _event.Value, answers ?? new Dictionary<string, string?>(), true));
            Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        }
    }

    private Task FullAsync(DateTime? start = null, DateTime? end = null, decimal? fee = null) =>
        InputAsync(1, start, end, fee).ContinueWith(t => EventAsync(t.Result, 1)).Unwrap();

    private async Task<RegistrationResult> JoinAsync(string userName)
    {
        await UserAsync(userName);
        return _result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.JoinWaitingListAsync(driver.Principal(userName), _event!.Value, new Dictionary<string, string?>(), true));
    }

    private async Task JoinedAsync(params string[] userNames)
    {
        foreach (var userName in userNames)
        {
            var result = await JoinAsync(userName);
            Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        }
    }

    private async Task<EventPageInfo> PageAsync(string? userName = null) =>
        (await driver.WithAsync<EventRegistrationService, EventPageInfo?>(async s =>
            await s.GetPageAsync(userName is null ? await driver.AdministratorAsync() : driver.Principal(userName), _event!.Value)))!;

    private async Task<Participant?> ParticipantAsync(string userName) =>
        (await PageAsync()).Participants.SingleOrDefault(p => p.User?.UserName == userName);

    private async Task<EventRegistrationStatus?> StatusAsync(string userName) => (await ParticipantAsync(userName))?.Status;

    private async Task CancelAsync(string userName = "user1")
    {
        driver.Server.Emails.Sent.Clear();
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.CancelOwnAsync(driver.Principal(userName), _event!.Value));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private async Task SaveAsync(Func<EventInput, EventInput> change)
    {
        var admin = await driver.AdministratorAsync();
        var ev = (await driver.WithAsync<EventService, EventSummary?>(s => s.GetAsync(admin, _event!.Value)))!;
        var input = new EventInput(ev.Name, ev.Description, ev.Start, ev.End, ev.Places, ev.Fee, ev.Responsible?.Id,
            ev.Resources.Select(r => new EventResourceInput(r.ResourceId, r.Mode, r.Instances)).ToList(),
            new EventRegistrationInput(ev.RegistrationEnabled, ev.RegistrationAccess, ev.RegistrationRoleIds, ev.CompletionRoleIds,
                ev.Questions.OrderBy(q => q.Position).Select(q => new EventQuestionInput(q.Label, q.Type, q.Required, q.MaxLength, q.Choices, q.Url)).ToList()));
        var result = await driver.WithAsync<EventService, EventResult>(s => s.SaveAsync(admin, _event!.Value, ev.ChangedAt, change(input), null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private IEnumerable<EmailMessage> MailsTo(string userName) => driver.Server.Emails.Sent.Where(m => m.To.Address == $"{userName}@example.org");

    private void ExpectRejected(RegistrationProblemCode code, string? field = null)
    {
        Assert.NotNull(_result);
        Assert.False(_result.Succeeded, "The operation succeeded.");
        Assert.Contains(_result.Problems, p => p.Code == code && (field is null || p.Field == field));
    }

    private static string[] Names(string list) => list.Split([", ", " and "], StringSplitOptions.None).Select(n => n.Trim('"')).ToArray();

    // --- Joining and order ---

    [Given(@"^an event with (\d+) places and (\d+) registrations$")]
    public async Task PlacesAndRegistrations(int places, int registrations) => await EventAsync(await InputAsync(places), registrations);

    [When(@"^""(\w+)"" (?:tries to join|joins) the waiting list$")]
    public async Task Joins(string userName) => await JoinAsync(userName);

    [Then(@"^""(\w+)"" is on the waiting list at position (\d+)$")]
    public async Task AtPosition(string userName, int position) => Assert.Equal(position, (await PageAsync(userName)).Position);

    [Then(@"^the request is rejected with ""places left""$")]
    public void PlacesLeft() => ExpectRejected(RegistrationProblemCode.PlacesLeft);

    [Given(@"^a full event with the required checkbox question ""([^""]+)""$")]
    public async Task FullWithQuestion(string label) =>
        await EventAsync(await InputAsync(1, registration: new EventRegistrationInput(true,
            Questions: [new EventQuestionInput(label, BookingAttributeType.Checkbox, true)])), 1,
            new Dictionary<string, string?> { ["q1"] = "true" });

    [When(@"^""(\w+)"" joins the waiting list without checking it$")]
    public async Task JoinsUnchecked(string userName) => await JoinAsync(userName);

    [Then(@"^the request is rejected with a message at the question$")]
    public void RejectedAtQuestion() => ExpectRejected(RegistrationProblemCode.Answer, BookingFields.Attribute("q1"));

    [Given(@"^a full event and ""(\w+)"" joined its waiting list$")]
    public async Task FullAndJoined(string userName)
    {
        await FullAsync();
        await JoinedAsync(userName);
    }

    [Given(@"^""(\w+)"" and ""(\w+)"" are on the waiting list(?: of a full event| in this order)$")]
    public async Task BothWaiting(string first, string second)
    {
        await FullAsync();
        await JoinedAsync(first, second);
    }

    [When(@"^""(\w+)"" leaves the waiting list$")]
    public async Task Leaves(string userName)
    {
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.LeaveWaitingListAsync(driver.Principal(userName), _event!.Value));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    // --- Promotion ---

    [Given(@"^an event with (\d+) places, (\d+) registrations and ""(\w+)"" (?:first )?on the waiting list$")]
    public async Task FullWithWaiting(int places, int registrations, string userName)
    {
        await EventAsync(await InputAsync(places), registrations);
        await JoinedAsync(userName);
    }

    [When(@"^a participant cancels their registration$")]
    public Task ParticipantCancels() => CancelAsync();

    [Then(@"^""(\w+)"" is registered and receives an email that a place became free$")]
    public async Task PromotedWithEmail(string userName)
    {
        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(userName));
        Assert.Single(MailsTo(userName), m => m.Type == EmailTypes.WaitingListPromoted);
    }

    [Given(@"^a full event with (\d+) places and (.+) on the waiting list in this order$")]
    public async Task FullWithList(int places, string list)
    {
        await EventAsync(await InputAsync(places), places);
        await JoinedAsync(Names(list));
    }

    [When(@"^an authorized user saves it with (\d+) places$")]
    public Task SavesWithPlaces(int places) => SaveAsync(input => input with { Places = places });

    [Then(@"^""(\w+)"" and ""(\w+)"" are registered and ""(\w+)"" is on the waiting list at position (\d+)$")]
    public async Task TwoPromoted(string first, string second, string waiting, int position)
    {
        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(first));
        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(second));
        Assert.Equal(position, (await PageAsync(waiting)).Position);
    }

    [Given(@"^""(\w+)"" joined the waiting list of a workshop with fee (\d+\.\d\d)$")]
    public async Task JoinedWithFee(string userName, decimal fee)
    {
        await FullAsync(fee: fee);
        await JoinedAsync(userName);
    }

    [When(@"^an authorized user changes the fee to (\d+\.\d\d) and a place becomes free$")]
    public async Task FeeChangedAndFreed(decimal fee)
    {
        await SaveAsync(input => input with { Fee = fee });
        await CancelAsync();
    }

    [Then(@"^the registration of ""(\w+)"" shows (\d+\.\d\d)$")]
    public async Task ShowsFee(string userName, decimal fee)
    {
        var participant = await ParticipantAsync(userName);
        Assert.Equal(EventRegistrationStatus.Registered, participant?.Status);
        Assert.Equal(fee, participant!.Fee);
    }

    [Given(@"^a full event with ""(\w+)"" and ""(\w+)"" on the waiting list in this order and the account of ""\1"" is deactivated$")]
    public async Task FirstDeactivated(string first, string second)
    {
        await FullAsync();
        await JoinedAsync(first, second);
        var result = await driver.WithAsync<UserAdminService, UserResult>(async s =>
            await s.SetDeactivatedAsync(await driver.AdministratorAsync(), driver.User(first).Id, true));
        Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(i => i.Code)));
    }

    [Then(@"^""(\w+)"" is registered and ""(\w+)"" stays on the waiting list$")]
    public async Task SecondPromoted(string promoted, string waiting)
    {
        Assert.Equal(EventRegistrationStatus.Registered, await StatusAsync(promoted));
        Assert.Equal(EventRegistrationStatus.Waiting, await StatusAsync(waiting));
    }

    [When(@"^a participant cancels and ""(\w+)"" registers at the same moment$")]
    public async Task CancelAndRegister(string userName)
    {
        await UserAsync(userName);
        await Task.WhenAll(
            Task.Run(() => driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.CancelOwnAsync(driver.Principal("user1"), _event!.Value))),
            Task.Run(() => driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
                s.RegisterAsync(driver.Principal(userName), _event!.Value, new Dictionary<string, string?>(), true))));
    }

    [Then(@"^the event has (\d+) registrations and at most one of ""(\w+)"" and ""(\w+)"" is registered$")]
    public async Task AtMostOne(int registrations, string first, string second)
    {
        var page = await PageAsync();
        Assert.Equal(registrations, page.Participants.Count(p => p.Status == EventRegistrationStatus.Registered));
        Assert.True(page.Participants.Count(p => p.Status == EventRegistrationStatus.Registered && p.User?.UserName is { } n && (n == first || n == second)) <= 1);
    }

    // --- End and removal ---

    [Given(@"^""(\w+)"" is on the waiting list of an event Tuesday (\d\d:\d\d)$")]
    public async Task WaitingTuesday(string userName, string start)
    {
        await FullAsync(service.At(start, 1), service.At(start, 1).AddHours(1));
        await JoinedAsync(userName);
    }

    [When(@"^it is Tuesday (\d\d:\d\d)$")]
    public async Task ItIsTuesday(string time)
    {
        driver.Server.Emails.Sent.Clear();
        driver.Server.SetLocal(service.At(time, 1));
        await driver.WithAsync<EventRegistrationService, int>(s => s.ProcessAsync());
    }

    [Then(@"^the entry of ""(\w+)"" is ended and ""\1"" receives an email with ""([^""]+)""$")]
    public async Task EndedWithEmail(string userName, string text)
    {
        Assert.Equal(EventRegistrationStatus.WaitingEnded, await StatusAsync(userName));
        var mail = Assert.Single(MailsTo(userName), m => m.Type == EmailTypes.WaitingListEnded);
        Assert.Contains(text, mail.TextBody, StringComparison.OrdinalIgnoreCase);
    }

    [Given(@"^""(\w+)"" is on the waiting list$")]
    public async Task Waiting(string userName)
    {
        await FullAsync();
        await JoinedAsync(userName);
    }

    [When(@"^the event is cancelled with reason ""([^""]+)""$")]
    public async Task EventCancelled(string reason)
    {
        driver.Server.Emails.Sent.Clear();
        await driver.CancelEventAsync(_event!.Value, reason);
    }

    [When(@"^""(\w+)"" removes ""(\w+)"" from the waiting list of ""[^""]+"" with reason ""([^""]+)""$")]
    public async Task Removes(string actor, string userName, string reason)
    {
        await FullAsync();
        await JoinedAsync(userName);
        driver.Server.Emails.Sent.Clear();
        var participant = (await ParticipantAsync(userName))!;
        var result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.RemoveFromWaitingListAsync(driver.Principal(actor), participant.RegistrationId, reason));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Then(@"^""(\w+)"" is not on the waiting list and receives an email with ""([^""]+)""$")]
    public async Task RemovedWithEmail(string userName, string reason)
    {
        Assert.Null((await PageAsync(userName)).Position);
        var mail = Assert.Single(MailsTo(userName), m => m.Type == EmailTypes.WaitingListRemoved);
        Assert.Contains(reason, mail.TextBody);
    }

    // --- Viewing and emails ---

    [Given(@"^a full event with (\d+) users on the waiting list$")]
    public async Task FullWithUsers(int count)
    {
        await FullAsync();
        await JoinedAsync([.. Enumerable.Range(1, count).Select(i => $"waiting{i}")]);
    }

    [When(@"^""(\w+)"" opens the event$")]
    public async Task Opens(string userName) => await UserAsync(userName);

    [Then(@"^""(\d+) on the waiting list"" is shown$")]
    public async Task CountShown(int count) => Assert.Equal(count, (await PageAsync("anna")).Waiting);

    [When(@"^""(\w+)"" joins the waiting list of ""[^""]+""$")]
    public async Task JoinsNamed(string userName)
    {
        await FullAsync();
        driver.Server.Emails.Sent.Clear();
        await JoinedAsync(userName);
    }

    [Then(@"^""(\w+)"" receives an email with position (\d+)$")]
    public void EmailWithPosition(string userName, int position)
    {
        var mail = Assert.Single(MailsTo(userName), m => m.Type == EmailTypes.WaitingListJoined);
        Assert.Contains($"{SlotterDriver.TextIn("en", "WaitingList_Field_Position")}: {position}", mail.TextBody);
    }

    [Given(@"^""(\w+)"" has no preferred language$")]
    public async Task NoPreferredLanguage(string userName)
    {
        await UserAsync(userName);
        await driver.SetPreferredCultureAsync(userName, null);
    }

    [Given(@"^""(\w+)"" joined the waiting list with German UI$")]
    public async Task JoinedGerman(string userName)
    {
        await FullAsync();
        await UserAsync(userName);
        var culture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
        try
        {
            await JoinedAsync(userName);
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    [When(@"^a participant cancels their registration with English UI$")]
    public async Task CancelsEnglish()
    {
        var culture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        try
        {
            await CancelAsync();
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    [Then(@"^the email to ""(\w+)"" is German$")]
    public void EmailGerman(string userName)
    {
        var mail = Assert.Single(MailsTo(userName), m => m.Type == EmailTypes.WaitingListPromoted);
        var german = SlotterDriver.TextIn("de", "Email_WaitingListPromoted_Subject");
        Assert.NotEqual(german, SlotterDriver.TextIn("en", "Email_WaitingListPromoted_Subject"));
        Assert.StartsWith(german.Split('{')[0], mail.Subject);
    }

    [Given(@"^""(\w+)"" is on the waiting list of an event Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task WaitingMonday(string userName, string start, string end)
    {
        await FullAsync(service.At(start), service.At(end));
        await JoinedAsync(userName);
    }

    [When(@"^the event is moved to Tuesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task Moved(string start, string end)
    {
        driver.Server.Emails.Sent.Clear();
        await SaveAsync(input => input with { Start = service.At(start, 1), End = service.At(end, 1) });
    }

    [Then(@"^""(\w+)"" receives an email with both periods$")]
    public void BothPeriods(string userName)
    {
        var mail = Assert.Single(MailsTo(userName), m => m.Type == EmailTypes.EventMoved);
        Assert.Contains(ServiceSteps.InEnglish(() => BookingFormat.Interval(service.At("09:45"), service.At("11:15"))), mail.TextBody);
        Assert.Contains(ServiceSteps.InEnglish(() => BookingFormat.Interval(service.At("09:45", 1), service.At("11:15", 1))), mail.TextBody);
    }

    // --- Event log and deleted accounts ---

    [Given(@"^""(\w+)"" is first on the waiting list of ""[^""]+""$")]
    public Task FirstWaiting(string userName) => Waiting(userName);

    [Then(@"^the event log contains ""registration created"" from the waiting list naming ""(\w+)"" and ""([^""]+)""$")]
    public async Task LogPromotion(string userName, string name) =>
        Assert.Contains(await service.EventLogAsync(), e => e.Contains("from the waiting list") && e.Contains(userName) && e.Contains(name));

    [When(@"^the account ""(\w+)"" is deleted$")]
    public async Task AccountDeleted(string userName)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, true));
        Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(i => i.Code)));
    }
}
