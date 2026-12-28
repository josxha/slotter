using Slotter.Time;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Events;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Events overview, event page, participant list and registrations in "my bookings". Events start today (Monday) or later at 14:00 and
/// last two hours unless a step says otherwise; registration is open to all signed-in users.
/// </summary>
[Binding]
[Scope(Feature = "event-registration-ui")]
public sealed partial class EventRegistrationUiSteps(SlotterDriver driver, QuizData quizzes)
{
    private const string Manager = "manager";
    /// <summary>An event open to all, arranged next to a restricted one, so the overview is shown with at least one entry.</summary>
    private const string OpenEvent = "Open workshop";
    private int? _eventId;
    private string? _name;
    private string? _url;
    /// <summary>Set by the manager's search: "only … is listed" then means the participant list, not the events overview.</summary>
    private bool _searchedParticipants;

    [Given(@"^""([^""]+)"" and ""([^""]+)"" are open for all signed-in users$")]
    public async Task OpenEvents(string first, string second)
    {
        await EventAsync(first, At("14:00", 1));
        await EventAsync(second, At("14:00", 2));
    }

    [When(@"^""(\w+)"" searches ""([^""]+)""$")]
    public async Task UserSearches(string userName, string text)
    {
        var page = await OpenAsync(userName, "/events");
        await Expect(page.GetByTestId("overview")).ToBeVisibleAsync();
        await page.GetByLabel(driver.Text("Event_Filter_Search")).FillAsync(text);
    }

    [Then(@"^only ""([^""]+)"" is listed$")]
    public async Task OnlyListed(string name)
    {
        var page = await driver.PageAsync();
        if (_searchedParticipants)
        {
            await Expect(page.GetByTestId("participants").Locator("tbody tr")).ToHaveCountAsync(1);
            await Expect(page.GetByTestId("participants").Locator("tbody tr")).ToContainTextAsync(name);
            return;
        }

        await Expect(page.GetByTestId("overview").Locator("tbody tr").GetByRole(AriaRole.Link)).ToHaveTextAsync([name]);
    }

    /// <summary>Also arranges <see cref="OpenEvent"/>, open to all signed-in users.</summary>
    [Given(@"^""([^""]+)"" is restricted to ""([^""]+)"" and ""(\w+)"" does not hold it$")]
    public async Task Restricted(string name, string role, string userName)
    {
        await UserAsync(userName);
        var roleId = await driver.RoleAsync(role);
        await EventAsync(OpenEvent, At("14:00", 1));
        await EventAsync(name, At("14:00", 1), registration: new EventRegistrationInput(true, EventRegistrationAccess.Roles, [roleId]));
    }

    /// <summary>The overview lists <see cref="OpenEvent"/> and no entry with that name.</summary>
    [Then(@"^""([^""]+)"" is not listed$")]
    public async Task NotListed(string name)
    {
        var links = (await driver.PageAsync()).GetByTestId("overview").Locator("tbody tr").GetByRole(AriaRole.Link);
        await Expect(links).ToHaveTextAsync([OpenEvent]);
    }

    /// <summary>The event asks the required checkbox "I accept the lab rules".</summary>
    [Given(@"^""([^""]+)"" has (\d+) free places$")]
    public async Task FreePlaces(string name, int places) =>
        await EventAsync(name, At("14:00", 1), places, questions: [new EventQuestionInput("I accept the lab rules", BookingAttributeType.Checkbox, true)]);

    [When(@"^""(\w+)"" opens it, checks the required question and selects ""Register""$")]
    public async Task RegistersOnPage(string userName)
    {
        var page = await OpenAsync(userName, $"/events/{_eventId}");
        await page.GetByLabel("I accept the lab rules").CheckAsync();
        await page.GetByTestId("register").ClickAsync();
    }

    /// <summary>The page shows the registration of the signed-in user, who registered in the When step; the free places in the spec's words.</summary>
    [Then(@"^""\w+"" is shown as registered and the page shows (\d+ free places?)$")]
    public async Task ShownRegistered(string freePlaces)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("registered")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("free-places")).ToHaveTextAsync(freePlaces);
    }

    /// <summary>One place, taken by "jdoe".</summary>
    [Given(@"^the event has no free place$")]
    public async Task NoFreePlace()
    {
        await UserAsync("jdoe");
        await driver.RegisterAsync("jdoe", await EventAsync("Laser cutter introduction", At("14:00", 1), 1));
    }

    [When(@"^""(\w+)"" opens it$")]
    public async Task OpensIt(string userName) => await OpenAsync(userName, $"/events/{_eventId}");

    [Then(@"^""Notify me when a place becomes free"" is shown instead of ""Register"" and ""no places left"" is shown$")]
    public async Task JoinInsteadOfRegister()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("join-waiting-list")).ToHaveTextAsync(driver.Text("WaitingList_Join"));
        await Expect(page.GetByTestId("register")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("register-problem")).ToContainTextAsync(driver.Text("Registration_Problem_NoPlacesLeft"));
    }

    /// <summary>One place, taken by "jdoe"; "ben" is on the waiting list.</summary>
    [Given(@"^the event has no free place and 1 user on the waiting list$")]
    public async Task NoFreePlaceOneWaiting()
    {
        await NoFreePlace();
        await UserAsync("ben");
        await driver.JoinWaitingListAsync("ben", _eventId!.Value);
    }

    [When(@"^""(\w+)"" opens it and selects ""(Notify me when a place becomes free|Stop notifications)""$")]
    public async Task OpensAndSelects(string userName, string button)
    {
        var page = await OpenAsync(userName, $"/events/{_eventId}");
        await page.GetByTestId(button == "Stop notifications" ? "leave-waiting-list" : "join-waiting-list").ClickAsync();
    }

    [Then(@"^the page states that ""\w+"" will be notified and shows ""(\d+) on the waiting list""$")]
    public async Task StatesNotified(int count)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("waiting")).ToContainTextAsync(driver.Text("WaitingList_YouAreWaiting"));
        await Expect(page.GetByTestId("waiting-count")).ToHaveTextAsync(driver.Text("WaitingList_Count", count));
    }

    /// <summary>One place, taken by "jdoe" or "anna"; <paramref name="userName"/> is on the waiting list.</summary>
    [Given(@"^""(\w+)"" is on the waiting list of a full event$")]
    public async Task WaitingFull(string userName) => await WaitingFor(userName, "Laser cutter introduction");

    [Then(@"^""(\w+)"" is not on the waiting list$")]
    public async Task NotWaiting(string userName)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("waiting-ended")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("join-waiting-list")).ToBeVisibleAsync();
    }

    /// <summary>One place, taken by "anna" (or "jdoe" if <paramref name="userName"/> is "anna"); <paramref name="userName"/> is on the waiting list.</summary>
    [Given(@"^""(\w+)"" is on the waiting list of ""([^""]+)""$")]
    public async Task WaitingFor(string userName, string name)
    {
        var id = await EventAsync(name, At("14:00", 1), 1);
        var participant = userName == "anna" ? "jdoe" : "anna";
        await UserAsync(participant);
        await driver.RegisterAsync(participant, id);
        await UserAsync(userName);
        await driver.JoinWaitingListAsync(userName, id);
    }

    [Then(@"^""([^""]+)"" shows ""waiting list""$")]
    public async Task OverviewShowsWaiting(string name)
    {
        var row = (await driver.PageAsync()).GetByTestId("overview").Locator("tbody tr").Filter(new() { HasText = name });
        await Expect(row.GetByTestId("waiting-chip")).ToHaveTextAsync(driver.Text("WaitingList_Title"));
    }

    [Then(@"^the section ""Events"" lists ""([^""]+)"" with ""waiting list""$")]
    public async Task SectionListsWaiting(string name)
    {
        var row = (await driver.PageAsync()).GetByTestId("my-registrations").Locator("tbody tr").Filter(new() { HasText = name });
        await Expect(row.GetByTestId("waiting-chip")).ToHaveTextAsync(driver.Text("WaitingList_Title"));
    }

    [Given(@"^""(\w+)"" is on the waiting list of an event tomorrow$")]
    public async Task WaitingTomorrow(string userName) => await WaitingFor(userName, "Laser cutter introduction");

    [When(@"^""(\w+)"" selects ""remove"" for ""(\w+)"" in the waiting list and confirms$")]
    public async Task RemovesWaiting(string staff, string userName)
    {
        await driver.CreateUserAsync(staff, [Permissions.ManageEvents], act: false);
        var page = await OpenAsync(staff, $"/events/{_eventId}");
        await page.GetByTestId("waiting-list").Locator("tr").Filter(new() { HasText = userName }).GetByTestId("remove-waiting").ClickAsync();
        await page.GetByTestId("remove-confirm").ClickAsync();
        await Expect(page.GetByTestId("waiting-list")).ToContainTextAsync(driver.Text("WaitingList_Empty"));
    }

    /// <summary>Reloads the page, so the list shows the saved state.</summary>
    [Then(@"^the waiting list does not show ""(\w+)""$")]
    public async Task WaitingListWithout(string userName)
    {
        var page = await driver.GotoAsync($"/events/{_eventId}");
        await Expect(page.GetByTestId("waiting-list")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("waiting-list")).Not.ToContainTextAsync(userName);
    }

    /// <summary>The event runs today 08:00–12:00 (the clock is at 09:00); "jdoe" registered the day before.</summary>
    [Given(@"^the event started and ""(\w+)"" is registered$")]
    public async Task StartedAndRegistered(string userName)
    {
        await UserAsync(userName);
        var id = await EventAsync("Laser cutter introduction", At("08:00"), end: At("12:00"));
        await driver.Server.AtAsync(At("09:00", -1), () => driver.RegisterAsync(userName, id));
    }

    /// <summary>Waits until the list has reloaded the saved mark (<c>data-saved</c> is rendered by the server).</summary>
    [When(@"^""(\w+)"" selects ""completed"" for ""(\w+)""$")]
    public async Task SelectsCompleted(string staff, string userName)
    {
        await driver.CreateUserAsync(staff, [Permissions.ManageEvents], act: false);
        var page = await OpenAsync(staff, $"/events/{_eventId}");
        await CompletedBox(page, userName).CheckAsync();
        await Expect(ParticipantRow(page, userName).GetByTestId("completed")).ToHaveAttributeAsync("data-saved", "true");
    }

    /// <summary>Reloads the page, so the mark is shown as saved.</summary>
    [Then(@"^the list shows ""(\w+)"" as completed$")]
    public async Task ShownCompleted(string userName)
    {
        var page = await driver.GotoAsync($"/events/{_eventId}");
        await Expect(CompletedBox(page, userName)).ToBeCheckedAsync();
    }

    /// <summary>Opens the new event form as the manager unless it is open, then selects a registration option.</summary>
    [When(@"^the user selects ""([^""]+)""$")]
    public async Task SelectsRegistration(string option)
    {
        var page = await driver.PageAsync();
        if (!new Uri(page.Url).AbsolutePath.EndsWith("/events/new", StringComparison.Ordinal))
        {
            await driver.EnsureUserAsync(Manager, Permissions.ManageEvents);
            page = await OpenAsync(Manager, "/events/new");
        }
        var radio = page.GetByTestId("registration-choice").GetByRole(AriaRole.Radio, new() { Name = option, Exact = true });
        await radio.CheckAsync();
        await Expect(radio).ToBeCheckedAsync();
    }

    [When(@"^the user adds a required checkbox ""([^""]+)"" with link `([^`]+)` and saves$")]
    public async Task AddsQuizQuestion(string label, string url)
    {
        var page = await driver.PageAsync();
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Event_Field_Name")), "Resin workshop");
        await page.GetByTestId("add-question").ClickAsync();
        var question = page.GetByTestId("question");
        await SlotterDriver.FillAsync(question.GetByLabel(driver.Text("Event_Question_Label")), label);
        await question.Locator(".mud-select").Filter(new() { Has = page.GetByTestId("question-type") }).First.ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = driver.Text("Event_QuestionType_Checkbox"), Exact = true }).ClickAsync();
        await question.GetByLabel(driver.Text("Event_Question_Required")).CheckAsync();
        await SlotterDriver.FillAsync(question.GetByLabel(driver.Text("Event_Question_Url")), url);
        await page.GetByTestId("save").ClickAsync();
        await Expect(page.GetByText(driver.Text("Event_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        (_name, _url) = (label, url);
    }

    [Then(@"^the completion roles and the questions are not shown$")]
    public async Task RegistrationSettingsHidden()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("completion-role")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("add-question")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("access-role-select")).ToHaveCountAsync(0);
    }

    [Then(@"^the role selection is shown$")]
    public async Task RoleSelectionShown()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("access-role-select")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("completion-role")).ToBeVisibleAsync();
    }

    [Then(@"^the event page shows the question with the label as link$")]
    public async Task QuestionWithLink()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/events/\d+$"));
        var link = page.GetByTestId("registration").GetByRole(AriaRole.Link, new() { Name = _name, Exact = true });
        await Expect(link).ToHaveAttributeAsync("href", _url!);
        // The question's checkbox has the link as its label, is required and marked with "*".
        var question = page.GetByTestId("registration").Locator("label")
            .Filter(new() { Has = page.GetByRole(AriaRole.Link, new() { Name = _name, Exact = true }) });
        await Expect(question.GetByRole(AriaRole.Checkbox)).ToHaveJSPropertyAsync("required", true);
        await Expect(question).ToHaveTextAsync(new Regex(@"\*\s*$"));
    }

    [Given(@"^""(\w+)"" is registered for ""([^""]+)"" on Monday$")]
    public async Task RegisteredMonday(string userName, string name)
    {
        await UserAsync(userName);
        await driver.RegisterAsync(userName, await EventAsync(name, At("14:00")));
    }

    [Then(@"^the section ""Events"" lists ""([^""]+)"" with a link to its page$")]
    public async Task SectionListsEvent(string name)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = driver.Text("MyBookings_Events"), Exact = true })).ToBeVisibleAsync();
        var link = page.GetByTestId("my-registrations").GetByRole(AriaRole.Link, new() { Name = name, Exact = true });
        await Expect(link).ToHaveAttributeAsync("href", $"events/{_eventId}");
    }

    [When(@"^""(\w+)"" opens an event page$")]
    public async Task OpensEventPage(string userName)
    {
        await EventAsync("Laser cutter introduction", At("14:00", 1));
        await UserAsync(userName);
        var page = await OpenAsync(userName, $"/events/{_eventId}");
        await Expect(page.GetByTestId("register")).ToBeVisibleAsync();
    }

    [Given(@"^""(\w+)"" and ""(\w+)"" are registered$")]
    public async Task BothRegistered(string first, string second)
    {
        await UserAsync(first);
        await UserAsync(second);
        var id = await EventAsync("Laser cutter introduction", At("14:00", 1));
        await driver.RegisterAsync(first, id);
        await driver.RegisterAsync(second, id);
    }

    [When(@"^the manager searches ""([^""]+)""$")]
    public async Task ManagerSearches(string text)
    {
        await driver.EnsureUserAsync(Manager, Permissions.ManageEvents);
        var page = await OpenAsync(Manager, $"/events/{_eventId}");
        await Expect(page.GetByTestId("participants").Locator("tbody tr")).ToHaveCountAsync(2);
        await page.GetByTestId("participants").GetByLabel(driver.Text("List_Search")).FillAsync(text);
        _searchedParticipants = true;
    }

    /// <summary>The event runs tomorrow 14:00–16:00, registration open to all signed-in users.</summary>
    private async Task EventUsingAsync(string responsible, string name, string resource)
    {
        await driver.CreateUserAsync(responsible, [Permissions.BookResources], act: false);
        var resourceId = await driver.CreateResourceAsync(resource);
        var start = At("14:00", 1);
        _eventId = await driver.CreateEventAsync(new EventInput(name, null, start, start.AddHours(2), null, null, driver.User(responsible).Id,
            [new EventResourceInput(resourceId, EventResourceMode.Use, null)], new EventRegistrationInput(true)));
    }

    [Given(@"^""(\w+)"" is responsible for the event ""([^""]+)"" that uses ""([^""]+)"" and does not hold ""View bookings""$")]
    public Task ResponsibleForEvent(string userName, string name, string resource) => EventUsingAsync(userName, name, resource);

    [Given(@"^""(\w+)"" is registered for the event ""([^""]+)"" that uses ""([^""]+)""$")]
    public async Task RegisteredForEventUsing(string userName, string name, string resource)
    {
        await EventUsingAsync("assistant", name, resource);
        await UserAsync(userName);
        await driver.RegisterAsync(userName, _eventId!.Value);
    }

    [When(@"^""(\w+)"" selects ""([^""]+)"" under ""Bookings"" on the event page$")]
    public async Task SelectsBooking(string userName, string resource)
    {
        var page = await OpenAsync(userName, $"/events/{_eventId}");
        await page.GetByTestId("event-bookings").GetByRole(AriaRole.Link, new() { Name = resource }).ClickAsync();
    }

    [Then(@"^the details page of the event's booking is shown$")]
    public async Task EventBookingDetailsShown()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("event-booking")).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/bookings/\d+$"));
    }

    [When(@"^""(\w+)"" opens the event page$")]
    public async Task OpensTheEventPage(string userName)
    {
        var page = await OpenAsync(userName, $"/events/{_eventId}");
        await Expect(page.GetByTestId("registration")).ToBeVisibleAsync();
    }

    [When(@"^the user enters minimum (\d+) and deadline (\d+) ""([^""]+)"" and saves$")]
    public async Task EntersMinimum(int minimum, int amount, string unit)
    {
        var page = await driver.PageAsync();
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Event_Field_Name")), "3D printing workshop");
        await driver.SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", At("14:00", 4));
        var fields = page.GetByTestId("minimum");
        var minimumField = fields.GetByLabel(driver.Text("Event_Field_Minimum"));
        await SlotterDriver.FillAsync(minimumField, minimum.ToString(CultureInfo.InvariantCulture));
        // The deadline fields appear once the server has the minimum, which a numeric field sends when it loses the focus.
        await minimumField.PressAsync("Tab");
        await SlotterDriver.FillAsync(fields.GetByLabel(driver.Text("Event_Field_MinimumLead")), amount.ToString(CultureInfo.InvariantCulture));
        var unitSelect = fields.GetByRole(AriaRole.Combobox, new() { Name = driver.Text("Field_Unit"), Exact = true });
        await unitSelect.ClickAsync();
        var key = Enum.GetNames<TimeUnit>().Single(u => driver.Text($"TimeUnit_{u}").Equals(unit, StringComparison.OrdinalIgnoreCase));
        await page.GetByRole(AriaRole.Option, new() { Name = driver.Text($"TimeUnit_{key}"), Exact = true }).ClickAsync();
        await Expect(unitSelect).ToHaveValueAsync(driver.Text($"TimeUnit_{key}"));
        await page.GetByTestId("save").ClickAsync();
        await Expect(page.GetByText(driver.Text("Event_Saved"), new() { Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^the event page shows the minimum of (\d+) participants$")]
    public async Task PageShowsMinimum(int minimum)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/events/\d+$"));
        await Expect(page.GetByTestId("minimum")).ToHaveTextAsync(MinimumNote(minimum, At("14:00", 2)));
    }

    [Then(@"^the minimum and the deadline are not shown$")]
    public async Task MinimumHidden()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByLabel(driver.Text("Event_Field_Minimum"))).ToHaveCountAsync(0);
        await Expect(page.GetByLabel(driver.Text("Event_Field_MinimumLead"))).ToHaveCountAsync(0);
    }

    [Given(@"^""([^""]+)"" on Friday (\d\d:\d\d) has minimum (\d+) and deadline (\d+) days$")]
    public async Task EventWithMinimum(string name, string time, int minimum, int days) =>
        await EventAsync(name, At(time, 4), registration: new EventRegistrationInput(true, MinimumParticipants: minimum,
            MinimumLead: new EventLead(days, TimeUnit.Days)));

    [When(@"^""(\w+)"" opens the event(?: on Monday)?$")]
    public async Task OpensEvent(string userName) => await OpenAsync(userName, $"/events/{_eventId}");

    [Then(@"^the page shows minimum (\d+) participants and deadline Wednesday (\d\d:\d\d)$")]
    public async Task NoteShown(int minimum, string time) =>
        await Expect((await driver.PageAsync()).GetByTestId("minimum")).ToHaveTextAsync(MinimumNote(minimum, At(time, 2)));

    [Given(@"^the deadline of ""([^""]+)"" passed with (\d+) registered participants$")]
    public async Task DeadlinePassed(string name, int registered)
    {
        await EventAsync(name, At("14:00", 4), registration: new EventRegistrationInput(true, MinimumParticipants: registered,
            MinimumLead: new EventLead(2, TimeUnit.Days)));
        for (var i = 1; i <= registered; i++)
        {
            await UserAsync($"user{i}");
            await driver.RegisterAsync($"user{i}", _eventId!.Value);
        }

        driver.Server.SetLocal(At("14:01", 2));
        await driver.WithAsync<EventService, int>(s => s.CancelBelowMinimumAsync());
    }

    [Then(@"^no minimum is shown$")]
    public async Task NoMinimum()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("free-places")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("minimum")).ToHaveCountAsync(0);
    }

    private string MinimumNote(int minimum, DateTime deadline) =>
        driver.Text("Event_MinimumNote", minimum, driver.InUiCulture(() => $"{deadline:dddd} {deadline:g}"));

    [Then(@"^no list ""Bookings"" is shown$")]
    public async Task NoBookingsList() => await Expect((await driver.PageAsync()).GetByTestId("event-bookings")).ToHaveCountAsync(0);

    private DateTime At(string time, int offset = 0) => driver.Day(offset, 0) + TimeSpan.Parse(time);

    private ILocator CompletedBox(IPage page, string userName) =>
        ParticipantRow(page, userName).GetByRole(AriaRole.Checkbox, new() { Name = driver.Text("Registration_Field_Completed") });

    private static ILocator ParticipantRow(IPage page, string userName) =>
        page.GetByTestId("participants").Locator("tbody tr").Filter(new() { HasText = userName });

    private async Task<IPage> OpenAsync(string userName, string path)
    {
        await UserAsync(userName);
        await driver.SignInAsync(userName);
        return await driver.GotoAsync(path);
    }

    private async Task UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }
    }

    private async Task<int> EventAsync(string name, DateTime start, int? places = null, DateTime? end = null, EventRegistrationInput? registration = null,
        IReadOnlyList<EventQuestionInput>? questions = null)
    {
        registration ??= new EventRegistrationInput(true, Questions: questions);
        _eventId = await driver.CreateEventAsync(new EventInput(name, null, start, end ?? start.AddHours(2), places, null, await driver.AdminIdAsync(), [],
            registration));
        return _eventId.Value;
    }
}
