using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.Events;
using Slotter.Localization;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Event registrations through <see cref="EventRegistrationService"/>. Events are created by the administrator, Monday 13:00–14:00
/// unless a step names another time, with "assistant" (holds "Manage events") responsible. "Monday" is today, 09:00.
/// </summary>
[Binding]
[Scope(Feature = "event-registration")]
public sealed partial class EventRegistrationSteps(SlotterDriver driver, ServiceSteps service, QuizData quizzes)
{
    private const string Introduction = "Laser cutter introduction";
    private int? _event;
    private EventResult? _save;
    private RegistrationResult? _result;
    private readonly Dictionary<string, RegistrationResult> _results = [];
    private EventPageInfo? _page;
    private bool _opened;
    private CultureInfo? _ui;

    // --- Helpers ---

    private async Task<string> UserAsync(string userName, params string[] permissions)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, userName == "assistant" && permissions.Length == 0 ? [Permissions.ManageEvents] : permissions, act: false);
        }

        return driver.User(userName).Id;
    }

    private async Task<EventInput> InputAsync(string name = Introduction, DateTime? start = null, DateTime? end = null, int? places = null,
        decimal? fee = null, EventRegistrationInput? registration = null) =>
        new(name, null, start ?? driver.Day(0, 13), end ?? driver.Day(0, 14), places, fee, await UserAsync("assistant"), [],
            registration ?? new EventRegistrationInput(true));

    private async Task<int> EventAsync(EventInput input) => (_event = await driver.CreateEventAsync(input)).Value;

    /// <summary>Role that the administrator (who saves events) and "assistant" (responsible) hold, so it can be a completion role.</summary>
    private async Task<string> CompletionRoleAsync(string name, params string[] permissions)
    {
        await UserAsync("assistant");
        return await driver.CreateRoleAsync(name, permissions, SlotterDriver.AdminName, "assistant");
    }

    private async Task<RegistrationResult> RegisterAsync(string userName, IReadOnlyDictionary<string, string?>? answers = null)
    {
        await UserAsync(userName);
        using var culture = CultureScope.Use(_ui ?? CultureInfo.CurrentUICulture);
        _result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.RegisterAsync(driver.Principal(userName), _event!.Value, answers ?? new Dictionary<string, string?>(), true));
        _results[userName] = _result;
        return _result;
    }

    private async Task RegisteredAsync(params string[] userNames)
    {
        foreach (var userName in userNames)
        {
            var result = await RegisterAsync(userName);
            Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        }
    }

    private async Task<EventPageInfo> PageAsync() =>
        (await driver.WithAsync<EventRegistrationService, EventPageInfo?>(async s => await s.GetPageAsync(await driver.AdministratorAsync(), _event!.Value)))!;

    private async Task<Participant> ParticipantAsync(string userName) =>
        (await PageAsync()).Participants.Single(p => p.User?.UserName == userName);

    private async Task<EventResult> SaveAsync(string? actor, int? id, EventInput input)
    {
        var principal = actor is null ? await driver.AdministratorAsync() : driver.Principal(actor);
        DateTime? changedAt = id is null ? null
            : (await driver.WithAsync<EventService, EventSummary?>(async s => await s.GetAsync(await driver.AdministratorAsync(), id.Value)))!.ChangedAt;
        _save = await driver.WithAsync<EventService, EventResult>(s => s.SaveAsync(principal, id, changedAt, input, null));
        if (_save.Succeeded)
        {
            _event = _save.Id;
        }

        return _save;
    }

    private async Task<EventInput> CurrentAsync()
    {
        var ev = (await driver.WithAsync<EventService, EventSummary?>(async s => await s.GetAsync(await driver.AdministratorAsync(), _event!.Value)))!;
        return new EventInput(ev.Name, ev.Description, ev.Start, ev.End, ev.Places, ev.Fee, ev.Responsible?.Id,
            ev.Resources.Select(r => new EventResourceInput(r.ResourceId, r.Mode, r.Instances)).ToList(),
            new EventRegistrationInput(ev.RegistrationEnabled, ev.RegistrationAccess, ev.RegistrationRoleIds, ev.CompletionRoleIds,
                ev.Questions.OrderBy(q => q.Position).Select(q => new EventQuestionInput(q.Label, q.Type, q.Required, q.MaxLength, q.Choices, q.Url)).ToList()));
    }

    private void ExpectRejected(RegistrationProblemCode code, string? field = null)
    {
        Assert.NotNull(_result);
        Assert.False(_result.Succeeded, "The operation succeeded.");
        Assert.Contains(_result.Problems, p => p.Code == code && (field is null || p.Field == field));
    }

    private void ExpectSaveRejected(EventProblemCode code, string field)
    {
        Assert.False(_save!.Succeeded, "The event was saved.");
        Assert.Contains(_save.Problems, p => p.Code == code && p.Field == field);
    }

    private async Task<bool> HoldsAsync(string userName, string role)
    {
        await using var db = await driver.DbAsync();
        var (userId, roleId) = (driver.User(userName).Id, driver.RoleId(role));
        return await db.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.RoleId == roleId);
    }

    private IEnumerable<EmailMessage> MailsTo(string userName) => driver.Server.Emails.Sent.Where(m => m.To.Address == $"{userName}@example.org");

    // --- Settings ---

    [When(@"^an authorized user saves ""([^""]+)"" with registration on, access restricted to role ""([^""]+)"", (\d+) places and completion role ""([^""]+)""$")]
    public async Task SavesSettings(string name, string access, int places, string completion)
    {
        var accessId = await driver.CreateRoleAsync(access, []);
        var completionId = await CompletionRoleAsync(completion);
        await SaveAsync(null, null, await InputAsync(name, places: places,
            registration: new EventRegistrationInput(true, EventRegistrationAccess.Roles, [accessId], [completionId])));
    }

    [Then(@"^the event shows these registration settings$")]
    public async Task ShowsSettings()
    {
        Assert.True(_save!.Succeeded, string.Join(", ", _save.Problems.Select(p => p.Code)));
        var ev = (await driver.WithAsync<EventService, EventSummary?>(async s => await s.GetAsync(await driver.AdministratorAsync(), _event!.Value)))!;
        Assert.True(ev.RegistrationEnabled);
        Assert.Equal(EventRegistrationAccess.Roles, ev.RegistrationAccess);
        Assert.Equal([driver.RoleId("3D printing basics")], ev.RegistrationRoleIds);
        Assert.Equal([driver.RoleId("3D printing advanced")], ev.CompletionRoleIds);
        Assert.Equal(5, ev.Places);
    }

    [When(@"^an authorized user saves ""([^""]+)"" with registration on and completion roles ""([^""]+)"" and ""([^""]+)""$")]
    public async Task SavesSeveralCompletionRoles(string name, string first, string second)
    {
        var ids = new[] { await CompletionRoleAsync(first), await CompletionRoleAsync(second) };
        await SaveAsync(null, null, await InputAsync(name, registration: new EventRegistrationInput(true, CompletionRoleIds: ids)));
    }

    [Then(@"^the event has the completion roles ""([^""]+)"" and ""([^""]+)""$")]
    public async Task HasCompletionRoles(string first, string second)
    {
        Assert.True(_save!.Succeeded, string.Join(", ", _save.Problems.Select(p => p.Code)));
        var ev = (await driver.WithAsync<EventService, EventSummary?>(async s => await s.GetAsync(await driver.AdministratorAsync(), _event!.Value)))!;
        Assert.Equal(new[] { driver.RoleId(first), driver.RoleId(second) }.Order(StringComparer.Ordinal), ev.CompletionRoleIds);
    }

    [When(@"^an event is saved with registration access ""selected roles"" and no role$")]
    public async Task SelectedRolesWithout() =>
        await SaveAsync(null, null, await InputAsync(registration: new EventRegistrationInput(true, EventRegistrationAccess.Roles, [])));

    [Then(@"^the save is rejected with a message at the (registration access|completion roles|places)$")]
    public void SaveRejectedAt(string field)
    {
        switch (field)
        {
            case "registration access":
                ExpectSaveRejected(EventProblemCode.AccessRolesRequired, EventFields.RegistrationAccess);
                break;
            case "completion roles":
                Assert.False(_save!.Succeeded, "The event was saved.");
                Assert.Contains(_save.Problems, p => p.Code is EventProblemCode.CompletionRoleNotHeld or EventProblemCode.CompletionRoleNotHeldByResponsible
                    or EventProblemCode.CompletionRoleBuiltIn && p.Field == EventFields.CompletionRole);
                break;
            default:
                ExpectSaveRejected(EventProblemCode.PlacesBelowRegistrations, EventFields.Places);
                break;
        }
    }

    [Given(@"^role ""(\w+)"" holds ""Manage users"" and ""(\w+)"" does not$")]
    public async Task StaffRole(string role, string userName)
    {
        await driver.CreateRoleAsync(role, [Permissions.ManageUsers]);
        await UserAsync(userName, Permissions.ManageEvents);
    }

    [Given(@"^role ""(\w+)"" holds no permission and ""(\w+)"" does not hold ""\1""$")]
    public async Task RoleWithoutPermissions(string role, string userName)
    {
        await driver.CreateRoleAsync(role, [], SlotterDriver.AdminName);
        await UserAsync(userName, Permissions.ManageEvents);
    }

    [Given(@"^""(\w+)"" holds ""(\w+)"" and ""(\w+)"" does not$")]
    public async Task ActorHoldsRole(string actor, string role, string other)
    {
        await UserAsync(actor, Permissions.ManageEvents);
        await UserAsync(other);
        await driver.CreateRoleAsync(role, [], actor);
    }

    [When(@"^""(\w+)"" saves an event with completion role ""(\w+)""$")]
    public async Task SavesWithCompletion(string actor, string role) =>
        await SaveAsync(actor, null, await InputAsync(registration: new EventRegistrationInput(true, CompletionRoleIds: [driver.RoleId(role)])));

    [When(@"^""(\w+)"" saves an event with responsible user ""(\w+)"" and completion role ""(\w+)""$")]
    public async Task SavesWithResponsible(string actor, string responsible, string role) =>
        await SaveAsync(actor, null, await InputAsync(registration: new EventRegistrationInput(true, CompletionRoleIds: [driver.RoleId(role)]))
            with { ResponsibleUserId = driver.User(responsible).Id });

    [When(@"^an authorized user saves an event with completion role `Signed-in users`$")]
    public async Task SavesWithSignedInUsers() =>
        await SaveAsync(null, null, await InputAsync(registration: new EventRegistrationInput(true, CompletionRoleIds: [BuiltInRoles.SignedInUsersId])));

    // --- Questions ---

    [Given(@"^the event has the required checkbox question ""([^""]+)""$")]
    public async Task RequiredCheckbox(string label) =>
        await EventAsync(await InputAsync(registration: new EventRegistrationInput(true,
            Questions: [new EventQuestionInput(label, BookingAttributeType.Checkbox, true)])));

    [When(@"^""(\w+)"" registers without checking it$")]
    public async Task RegistersUnchecked(string userName) => await RegisterAsync(userName);

    [Then(@"^the registration is rejected with a message at the question$")]
    public void RejectedAtQuestion() => ExpectRejected(RegistrationProblemCode.Answer, BookingFields.Attribute("q1"));

    // --- Who may register ---

    private async Task RestrictedAsync(string name, string role)
    {
        var roleId = await driver.CreateRoleAsync(role, []);
        await EventAsync(await InputAsync(name, registration: new EventRegistrationInput(true, EventRegistrationAccess.Roles, [roleId])));
    }

    [Given(@"^""([^""]+)"" is restricted to ""([^""]+)"" and ""(\w+)"" does not hold it$")]
    public async Task Restricted(string name, string role, string userName)
    {
        await RestrictedAsync(name, role);
        await UserAsync(userName, Permissions.BookResources);
    }

    [When(@"^""(\w+)"" tries to register$")]
    public async Task TriesToRegister(string userName) => await RegisterAsync(userName);

    [Then(@"^the registration is rejected with ""([^""]+)""$")]
    public void RejectedWith(string message) => ExpectRejected(message switch
    {
        "not found" => RegistrationProblemCode.NotFound,
        "registration closed" => RegistrationProblemCode.Closed,
        "quiz not passed" => RegistrationProblemCode.QuizNotPassed,
        _ => throw new ArgumentException(message),
    });

    [Given(@"^the same event and ""(\w+)"" holds ""Manage events"" but not ""([^""]+)""$")]
    public async Task SameEventManager(string userName, string role)
    {
        await RestrictedAsync("Advanced 3D printing", role);
        await UserAsync(userName, Permissions.ManageEvents);
    }

    [When(@"^""(\w+)"" opens the event$")]
    public async Task OpensEvent(string userName)
    {
        await UserAsync(userName);
        _page = await driver.WithAsync<EventRegistrationService, EventPageInfo?>(s => s.GetPageAsync(driver.Principal(userName), _event!.Value));
        _opened = true;
    }

    [Then(@"^the page shows ""no permission for this event"" instead of ""Register""$")]
    public void NoPermissionShown()
    {
        Assert.NotNull(_page);
        Assert.Equal(RegistrationProblemCode.NoAccess, _page.RegisterProblem);
    }

    [Given(@"^""([^""]+)"" with access ""all signed-in users"" and ""(\w+)"" holds no role$")]
    public async Task AllUsers(string name, string userName)
    {
        await EventAsync(await InputAsync(name));
        await UserAsync(userName);
    }

    [When(@"^""(\w+)"" registers$")]
    public async Task Registers(string userName) => await RegisterAsync(userName);

    [Then(@"^""(\w+)"" is registered$")]
    public async Task IsRegistered(string userName)
    {
        Assert.True(_results[userName].Succeeded, string.Join(", ", _results[userName].Problems.Select(p => p.Code)));
        Assert.Equal(EventRegistrationStatus.Registered, (await ParticipantAsync(userName)).Status);
    }

    [Given(@"^the event started 10 minutes ago$")]
    public async Task Started()
    {
        await EventAsync(await InputAsync(start: driver.Day(0, 9), end: driver.Day(0, 11)));
        driver.Server.SetLocal(driver.Day(0, 9, 10));
    }

    [Given(@"^an event with (\d+) places and (\d+) registrations$")]
    public async Task PlacesAndRegistrations(int places, int registrations)
    {
        await EventAsync(await InputAsync(places: places));
        await RegisteredAsync([.. Enumerable.Range(1, registrations).Select(i => $"user{i}")]);
    }

    [When(@"^""(\w+)"" and ""(\w+)"" register at the same moment$")]
    public async Task RegisterConcurrently(string first, string second)
    {
        await UserAsync(first);
        await UserAsync(second);
        var tasks = new[] { first, second }.Select(u => Task.Run(() => driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.RegisterAsync(driver.Principal(u), _event!.Value, new Dictionary<string, string?>(), true)))).ToArray();
        var results = await Task.WhenAll(tasks);
        (_results[first], _results[second]) = (results[0], results[1]);
    }

    [Then(@"^exactly one of them is registered and the other gets ""no places left""$")]
    public async Task ExactlyOne()
    {
        var results = _results.Where(r => r.Key is "jdoe" or "anna").Select(r => r.Value).ToList();
        Assert.Single(results, r => r.Succeeded);
        Assert.Single(results, r => r.Problems.Any(p => p.Code == RegistrationProblemCode.NoPlacesLeft));
        Assert.Equal(5, (await PageAsync()).Participants.Count(p => p.Status == EventRegistrationStatus.Registered));
    }

    // --- Registration data ---

    [Given(@"^""(\w+)"" registered for a workshop with fee (\d+\.\d\d)$")]
    public async Task RegisteredWithFee(string userName, decimal fee)
    {
        await EventAsync(await InputAsync("Workshop", fee: fee));
        await RegisteredAsync(userName);
    }

    [When(@"^an authorized user changes the fee to (\d+\.\d\d)$")]
    public async Task ChangesFee(decimal fee)
    {
        var result = await SaveAsync(null, _event, (await CurrentAsync()) with { Fee = fee });
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Then(@"^the registration of ""(\w+)"" still shows (\d+\.\d\d)$")]
    public async Task StillShows(string userName, decimal fee) => Assert.Equal(fee, (await ParticipantAsync(userName)).Fee);

    [Given(@"^""(\w+)"" was marked as paid and then cancelled the registration$")]
    public async Task PaidAndCancelled(string userName)
    {
        await RegisteredWithFee(userName, 20m);
        await UserAsync("assistant");
        var participant = await ParticipantAsync(userName);
        Assert.True((await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.SetPaidAsync(driver.Principal("assistant"), participant.RegistrationId, true))).Succeeded);
        Assert.True((await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.CancelOwnAsync(driver.Principal(userName), _event!.Value))).Succeeded);
    }

    [When(@"^""(\w+)"" registers again$")]
    public async Task RegistersAgain(string userName) => await RegisteredAsync(userName);

    [Then(@"^the registration of ""(\w+)"" is not marked as paid$")]
    public async Task NotPaid(string userName)
    {
        var participant = await ParticipantAsync(userName);
        Assert.Equal(EventRegistrationStatus.Registered, participant.Status);
        Assert.Null(participant.PaidAt);
    }

    [Given(@"^""(\w+)"" is registered for an event tomorrow$")]
    public async Task RegisteredTomorrow(string userName)
    {
        await EventAsync(await InputAsync(start: driver.Day(1, 13), end: driver.Day(1, 14)));
        await RegisteredAsync(userName);
    }

    [When(@"^""(\w+)"" cancels and registers again$")]
    public async Task CancelsAndRegisters(string userName)
    {
        Assert.True((await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.CancelOwnAsync(driver.Principal(userName), _event!.Value))).Succeeded);
        await RegisteredAsync(userName);
    }

    [Then(@"^""(\w+)"" is registered once$")]
    public async Task RegisteredOnce(string userName)
    {
        var participant = Assert.Single((await PageAsync()).Participants, p => p.User?.UserName == userName);
        Assert.Equal(EventRegistrationStatus.Registered, participant.Status);
    }

    // --- Removal and cancellation ---

    private async Task RemoveAsync(string actor, string userName, string name, string? reason)
    {
        await EventAsync(await InputAsync(name));
        await RegisteredAsync(userName);
        await UserAsync(actor);
        var participant = await ParticipantAsync(userName);
        driver.Server.Emails.Sent.Clear();
        _result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.RemoveAsync(driver.Principal(actor), participant.RegistrationId, reason));
        Assert.True(_result.Succeeded, string.Join(", ", _result.Problems.Select(p => p.Code)));
    }

    [When(@"^""(\w+)"" removes ""(\w+)"" from ""([^""]+)"" with reason ""([^""]+)""$")]
    public Task RemovesWithReason(string actor, string userName, string name, string reason) => RemoveAsync(actor, userName, name, reason);

    [When(@"^""(\w+)"" removes ""(\w+)"" from ""([^""]+)""$")]
    public Task Removes(string actor, string userName, string name) => RemoveAsync(actor, userName, name, null);

    [Then(@"^the registration of ""(\w+)"" is cancelled and ""\w+"" receives an email with ""([^""]+)""$")]
    public async Task RemovedWithEmail(string userName, string reason)
    {
        var participant = await ParticipantAsync(userName);
        Assert.Equal((EventRegistrationStatus.Cancelled, reason), (participant.Status, participant.CancellationReason));
        var mail = Assert.Single(MailsTo(userName));
        Assert.Equal(EmailTypes.EventRegistrationRemoved, mail.Type);
        Assert.Contains(reason, mail.TextBody);
    }

    [Given(@"^an event with (\d+) registered participants$")]
    public async Task RegisteredParticipants(int count)
    {
        await EventAsync(await InputAsync(places: 5));
        await RegisteredAsync([.. Enumerable.Range(1, count).Select(i => $"user{i}")]);
    }

    [When(@"^an authorized user saves it with (\d+) places$")]
    public async Task SavesWithPlaces(int places) => await SaveAsync(null, _event, (await CurrentAsync()) with { Places = places });

    [Given(@"^""(\w+)"" and ""(\w+)"" are registered$")]
    public async Task BothRegistered(string first, string second)
    {
        await EventAsync(await InputAsync());
        await RegisteredAsync(first, second);
    }

    [When(@"^the event is cancelled with reason ""([^""]+)""$")]
    public async Task EventCancelled(string reason)
    {
        driver.Server.Emails.Sent.Clear();
        await driver.CancelEventAsync(_event!.Value, reason);
    }

    [Then(@"^both registrations are cancelled and both participants receive an email with ""([^""]+)""$")]
    public async Task BothCancelled(string reason)
    {
        Assert.All((await PageAsync()).Participants, p => Assert.Equal(EventRegistrationStatus.Cancelled, p.Status));
        foreach (var userName in new[] { "jdoe", "anna" })
        {
            var mail = Assert.Single(MailsTo(userName));
            Assert.Equal(EmailTypes.EventRegistrationEventCancelled, mail.Type);
            Assert.Contains(reason, mail.TextBody);
        }
    }

    // --- Completion and payment ---

    private async Task<RegistrationResult> CompleteAsync(string actor, string userName)
    {
        var participant = await ParticipantAsync(userName);
        return _result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.SetCompletedAsync(driver.Principal(actor), participant.RegistrationId, true));
    }

    [Given(@"^""([^""]+)"" with completion role ""(\w+)"" has started and ""(\w+)"" is registered$")]
    public async Task CompletionStarted(string name, string role, string userName)
    {
        var roleId = await CompletionRoleAsync(role);
        await driver.CreateResourceAsync("Laser cutter", accessRoles: [role]);
        await EventAsync(await InputAsync(name, registration: new EventRegistrationInput(true, CompletionRoleIds: [roleId])));
        await UserAsync(userName, Permissions.BookResources);
        await RegisteredAsync(userName);
        driver.Server.SetLocal(driver.Day(0, 13, 30));
    }

    [When(@"^""(\w+)"" marks ""(\w+)"" as completed$")]
    public async Task MarksCompleted(string actor, string userName)
    {
        await UserAsync(actor);
        var result = await CompleteAsync(actor, userName);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Then(@"^""(\w+)"" holds ""(\w+)"" and may book ""([^""]+)"" restricted to ""\w+""$")]
    public async Task HoldsAndMayBook(string userName, string role, string resource)
    {
        Assert.True(await HoldsAsync(userName, role));
        var id = driver.User(userName).Id;
        var issues = await driver.WithAsync<ResourceService, List<BookingIssue>?>(s =>
            s.CheckBookingAsync(id, id, driver.Resource(resource), driver.Day(1, 13), driver.Day(1, 14), []));
        Assert.Empty(issues!);
    }

    [Given(@"^""([^""]+)"" with completion role ""(\w+)"" \(holds ""Manage users""\) has started, ""(\w+)"" holds ""Manage events"" but not ""Manage users"" and ""(\w+)"" is registered$")]
    public async Task StaffTraining(string name, string role, string actor, string userName)
    {
        var roleId = await CompletionRoleAsync(role, Permissions.ManageUsers);
        await EventAsync(await InputAsync(name, registration: new EventRegistrationInput(true, CompletionRoleIds: [roleId])));
        await UserAsync(actor, Permissions.ManageEvents);
        await UserAsync(userName, Permissions.BookResources);
        await RegisteredAsync(userName);
        driver.Server.SetLocal(driver.Day(0, 13, 30));
    }

    [Given(@"^""([^""]+)"" with completion roles ""([^""]+)"" and ""([^""]+)"" has started, ""(\w+)"" is registered and holds ""\2""$")]
    public async Task SeveralRolesStarted(string name, string first, string second, string userName)
    {
        var ids = new[] { await CompletionRoleAsync(first), await CompletionRoleAsync(second) };
        await EventAsync(await InputAsync(name, registration: new EventRegistrationInput(true, CompletionRoleIds: ids)));
        await UserAsync(userName, Permissions.BookResources);
        await driver.AddToRoleAsync(userName, first);
        await RegisteredAsync(userName);
        driver.Server.SetLocal(driver.Day(0, 13, 30));
    }

    [Then(@"^""(\w+)"" holds ""([^""]+)""$")]
    public async Task HoldsRole(string userName, string role) => Assert.True(await HoldsAsync(userName, role));

    [Then(@"^""(\w+)"" holds ""([^""]+)"" and ""([^""]+)""$")]
    public async Task HoldsRoles(string userName, string first, string second)
    {
        Assert.True(await HoldsAsync(userName, first));
        Assert.True(await HoldsAsync(userName, second));
    }

    [When(@"^""(\w+)"" tries to mark a participant of an event that has not started$")]
    public async Task MarksBeforeStart(string actor)
    {
        await EventAsync(await InputAsync());
        await RegisteredAsync("jdoe");
        await UserAsync(actor);
        await CompleteAsync(actor, "jdoe");
    }

    [Then(@"^the change is rejected with ""event has not started""$")]
    public void NotStarted() => ExpectRejected(RegistrationProblemCode.NotStarted);

    [When(@"^""(\w+)"" marks the fee as paid$")]
    public async Task MarksPaid(string actor)
    {
        await UserAsync(actor);
        var participant = await ParticipantAsync("jdoe");
        _result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.SetPaidAsync(driver.Principal(actor), participant.RegistrationId, true));
    }

    private string? _details;

    [Given(@"^""(\w+)"" registered for a workshop with fee (\d+\.\d\d) with (\d+\.\d\d) from the wallet$")]
    public async Task RegisteredPartlyFromWallet(string userName, decimal fee, decimal wallet)
    {
        await EventAsync(await InputAsync("Workshop", fee: fee));
        await UserAsync(userName);
        await driver.CreditWalletAsync(userName, wallet);
        _result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s => s.RegisterAsync(driver.Principal(userName), _event!.Value,
            new Dictionary<string, string?>(), true, new RegistrationCharge(null, null, UseWallet: true)));
        Assert.True(_result.Succeeded, string.Join(", ", _result.Problems.Select(p => p.Code)));
    }

    [When(@"^""(\w+)"" marks the fee as paid with payment details ""([^""]+)""$")]
    public async Task MarksPaidWithDetails(string actor, string details)
    {
        await UserAsync(actor);
        var participant = await ParticipantAsync("jdoe");
        _details = details;
        _result = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.SetPaidAsync(driver.Principal(actor), participant.RegistrationId, true, details: details));
    }

    [Then(@"^the participant list shows ""(\w+)"" as paid with (\d+\.\d\d) from the wallet and (\d+\.\d\d) manual$")]
    public async Task ShownPaidWithParts(string userName, decimal wallet, decimal manual)
    {
        Assert.True(_result!.Succeeded, string.Join(", ", _result.Problems.Select(p => p.Code)));
        var participant = await ParticipantAsync(userName);
        Assert.Equal((Slotter.Payments.PaymentStatus.Paid, wallet, manual), (participant.Payment.Status, participant.Payment.Wallet, participant.Payment.Manual));
        Assert.Equal(_details, participant.PaymentDetails);
    }

    [Then(@"^the participant list shows ""(\w+)"" as paid$")]
    public async Task ShownPaid(string userName)
    {
        Assert.True(_result!.Succeeded);
        Assert.NotNull((await ParticipantAsync(userName)).PaidAt);
    }

    // --- Viewing ---

    [Given(@"^""([^""]+)"" is restricted to ""([^""]+)"" and ""(\w+)"" neither holds it nor is registered$")]
    public Task NeitherHolds(string name, string role, string userName) => Restricted(name, role, userName);

    [Given(@"^""(\w+)"" was on the waiting list of ""([^""]+)"" and no longer holds ""([^""]+)""$")]
    public async Task FormerWaiting(string userName, string name, string role)
    {
        var roleId = await driver.CreateRoleAsync(role, []);
        await EventAsync(await InputAsync(name, places: 1, registration: new EventRegistrationInput(true, EventRegistrationAccess.Roles, [roleId])));
        await UserAsync("user1", Permissions.BookResources);
        await UserAsync(userName, Permissions.BookResources);
        await driver.AddToRoleAsync("user1", role);
        await driver.AddToRoleAsync(userName, role);
        await RegisteredAsync("user1");
        var joined = await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.JoinWaitingListAsync(driver.Principal(userName), _event!.Value, new Dictionary<string, string?>(), true));
        Assert.True(joined.Succeeded, string.Join(", ", joined.Problems.Select(p => p.Code)));
        Assert.True((await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.LeaveWaitingListAsync(driver.Principal(userName), _event!.Value))).Succeeded);
        await using var db = await driver.DbAsync();
        var userId = driver.User(userName).Id;
        await db.UserRoles.Where(ur => ur.UserId == userId && ur.RoleId == roleId).ExecuteDeleteAsync();
    }

    [Then(@"^""not found"" is shown$")]
    public void NotFound()
    {
        Assert.True(_opened);
        Assert.Null(_page);
    }

    // --- Emails ---

    [Given(@"^""(\w+)"" is responsible for ""([^""]+)"", which has registration off, and does not hold ""Manage events""$")]
    public async Task ResponsibleWithoutManage(string userName, string name)
    {
        var id = await UserAsync(userName, Permissions.BookResources);
        await EventAsync(await InputAsync(name, registration: EventRegistrationInput.Off) with { ResponsibleUserId = id });
    }

    [Then(@"^the event is shown$")]
    public void EventShown()
    {
        Assert.True(_opened);
        Assert.NotNull(_page);
    }

    [Given(@"^""(\w+)"" is responsible for ""([^""]+)""$")]
    public async Task Responsible(string userName, string name) => await EventAsync(await InputAsync(name));

    [Given(@"^""(\w+)"" is responsible for ""([^""]+)"" and has the preferred language (English|German)$")]
    public async Task ResponsibleWithLanguage(string userName, string name, string language)
    {
        await EventAsync(await InputAsync(name));
        await driver.SetPreferredCultureAsync(userName, SlotterDriver.CultureOf(language));
    }

    [Given(@"^""(\w+)"" has no preferred language$")]
    public async Task NoPreferredLanguage(string userName)
    {
        await UserAsync(userName);
        await driver.SetPreferredCultureAsync(userName, null);
    }

    /// <summary>Applies to the registrations of the following steps.</summary>
    [Given(@"^the UI language is German$")]
    public void UiGerman() => _ui = CultureInfo.GetCultureInfo("de");

    [Then(@"^the notice to ""(\w+)"" is (English|German)$")]
    public void NoticeIn(string userName, string language) =>
        EmailLanguage.Expect(Assert.Single(MailsTo(userName), m => m.Type == EmailTypes.EventRegistrationNotice), language);

    [Then(@"^""(\w+)"" receives a confirmation and ""(\w+)"" receives a notice naming ""\w+""$")]
    public void ConfirmationAndNotice(string participant, string responsible)
    {
        Assert.True(_results[participant].Succeeded);
        Assert.Contains(MailsTo(participant), m => m.Type == EmailTypes.EventRegistered && m.TextBody.Contains(Introduction));
        Assert.Contains(MailsTo(responsible), m => m.Type == EmailTypes.EventRegistrationNotice && m.TextBody.Contains(participant));
    }

    [Given(@"^""(\w+)"" is registered for an event Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task RegisteredMonday(string userName, string start, string end)
    {
        await EventAsync(await InputAsync(start: service.At(start), end: service.At(end)));
        await RegisteredAsync(userName);
    }

    [When(@"^an authorized user tries to move the event to Tuesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task TriesToMove(string start, string end)
    {
        driver.Server.Emails.Sent.Clear();
        var result = await SaveAsync(null, _event, (await CurrentAsync()) with { Start = service.At(start, 1), End = service.At(end, 1) });
        Assert.Contains(result.Problems, p => p.Code == EventProblemCode.PeriodFixed);
    }

    [Then(@"^""(\w+)"" receives no email$")]
    public void NoEmail(string userName) => Assert.Empty(MailsTo(userName));

    // --- Reminder ---

    [Given(@"^lead time (\d+) and ""(\w+)"" registered Monday 09:00 for an event Tuesday (\d\d:\d\d)$")]
    public async Task LeadAndRegistered(int lead, string userName, string start)
    {
        driver.Configure("Bookings:ReminderLeadMinutes", lead.ToString(CultureInfo.InvariantCulture));
        await EventAsync(await InputAsync(start: service.At(start, 1), end: service.At(start, 1).AddHours(1)));
        await RegisteredAsync(userName);
    }

    private async Task SendRemindersAsync()
    {
        await driver.Server.Services.GetServices<IHostedService>().OfType<BookingReminderService>().Single().SendDueAsync();
    }

    [When(@"^it is Monday (\d\d:\d\d)$")]
    public async Task ItIs(string time)
    {
        driver.Server.SetLocal(service.At(time));
        await SendRemindersAsync();
    }

    [Then(@"^""(\w+)"" receives a reminder for the event$")]
    public void ReceivesReminder(string userName) =>
        Assert.Contains(MailsTo(userName), m => m.Type == EmailTypes.EventReminder && m.TextBody.Contains(Introduction));

    [Given(@"^""(\w+)"" registered with German UI$")]
    public async Task RegisteredGerman(string userName)
    {
        await EventAsync(await InputAsync(start: service.At("13:00", 1), end: service.At("14:00", 1)));
        await UserAsync(userName);
        var culture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
        try
        {
            await RegisteredAsync(userName);
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    [When(@"^the reminder is sent$")]
    public async Task ReminderSent()
    {
        driver.Server.SetLocal(service.At("13:00"));
        await SendRemindersAsync();
    }

    [Then(@"^the reminder is German$")]
    public void ReminderGerman()
    {
        var mail = Assert.Single(MailsTo("jdoe"), m => m.Type == EmailTypes.EventReminder);
        var german = SlotterDriver.TextIn("de", "Email_EventReminder_Subject");
        var english = SlotterDriver.TextIn("en", "Email_EventReminder_Subject");
        Assert.NotEqual(german, english);
        var prefix = german.Split('{')[0];
        Assert.StartsWith(prefix, mail.Subject);
    }

    // --- Event log ---

    [Then(@"^the event log contains ""registration cancelled"" naming ""(\w+)"", ""(\w+)"" and ""([^""]+)""$")]
    public async Task LogRemoval(string actor, string userName, string name) =>
        Assert.Contains(await service.EventLogAsync(), e => e.Contains("cancel", StringComparison.OrdinalIgnoreCase) && e.Contains(actor) && e.Contains(userName) && e.Contains(name));

    // --- Deleted accounts ---

    [Given(@"^""(\w+)"" is registered for an upcoming event with (\d+) places and (\d+) registrations$")]
    public async Task FullEvent(string userName, int places, int registrations)
    {
        await EventAsync(await InputAsync(places: places, start: service.At("13:00", 7), end: service.At("14:00", 7)));
        await RegisteredAsync([userName, .. Enumerable.Range(1, registrations - 1).Select(i => $"user{i}")]);
    }

    private async Task DeleteAccountAsync(string userName, bool deleteOwnedData)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, deleteOwnedData));
        Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(i => i.Code)));
    }

    [When(@"^the account ""(\w+)"" is deleted$")]
    public Task AccountDeleted(string userName) => DeleteAccountAsync(userName, true);

    [Then(@"^the event has (\d+) registrations and one free place$")]
    public async Task FreePlace(int registrations)
    {
        var page = await PageAsync();
        Assert.Equal(registrations, page.Participants.Count(p => p.Status == EventRegistrationStatus.Registered));
        Assert.Equal(1, page.FreePlaces);
    }

    [Given(@"^""(\w+)"" completed an event last month$")]
    public async Task CompletedLastMonth(string userName)
    {
        var start = driver.Day(-30, 13);
        await EventAsync(await InputAsync(start: start, end: start.AddHours(1), registration: new EventRegistrationInput(true,
            Questions: [new EventQuestionInput("Experience", BookingAttributeType.Text, false, 200)])));
        await UserAsync(userName);
        await UserAsync("assistant");
        await driver.Server.AtAsync(start.AddDays(-1), async () =>
            Assert.True((await RegisterAsync(userName, new Dictionary<string, string?> { ["q1"] = "Some" })).Succeeded));
        await driver.Server.AtAsync(start.AddMinutes(30), async () => Assert.True((await CompleteAsync("assistant", userName)).Succeeded));
    }

    [When(@"^the account ""(\w+)"" is deleted and owned data is kept$")]
    public Task DeletedKept(string userName) => DeleteAccountAsync(userName, false);

    [Then(@"^the event lists a completed registration of ""deleted user"" without answers$")]
    public async Task CompletedDeletedUser()
    {
        var participant = Assert.Single((await PageAsync()).Participants);
        Assert.Null(participant.User);
        Assert.NotNull(participant.CompletedAt);
        Assert.Empty(participant.Answers);
    }
}
