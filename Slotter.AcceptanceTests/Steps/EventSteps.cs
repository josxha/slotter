using Slotter.Time;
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
/// Event management pages. Events a step arranges without a time are tomorrow and block "Laser cutter"; "Prusa MK4" has 4 instances.
/// </summary>
[Binding]
[Scope(Feature = "event-management-ui")]
public sealed class EventSteps(SlotterDriver driver)
{
    private const string Laser = "Laser cutter";
    private const string Manage = "/events?tab=manage";
    private const string Reason = "Trainer ill";
    private int? _eventId;
    private int? _bookingId;
    private string? _name;
    private string? _question;
    private DateTime _start;
    private DateTime _end;

    /// <summary>The events overview lists an upcoming event, so its row and page can show (or not show) management functions.</summary>
    [BeforeScenario]
    public void ArrangeEventOnOpen() =>
        driver.BeforeOpen = async path =>
        {
            if (path == "/events")
            {
                await ResourcesAsync();
                _eventId = await driver.CreateEventAsync(new EventInput("Workshop", null, driver.Day(1, 8), driver.Day(1, 10), null, null,
                    await driver.AdminIdAsync(), [new EventResourceInput(driver.Resource(Laser), EventResourceMode.Block, null)],
                    new EventRegistrationInput(true)));
            }
        };

    [Then(@"^the events overview is shown without management functions$")]
    public async Task OverviewWithoutManagement()
    {
        var page = await driver.PageAsync();
        await driver.ExpectNoAccessDeniedAsync();
        await Expect(page.GetByRole(AriaRole.Tab, new() { Name = driver.Text("Event_Tab_Upcoming") })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Tab, new() { Name = driver.Text("Event_Tab_Manage") })).ToHaveCountAsync(0);
        await Expect(page.GetByText(driver.Text("Event_List_New"))).ToHaveCountAsync(0);
        var row = page.GetByTestId("overview").Locator("tbody tr").Filter(new() { HasText = "Workshop" });
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
        await Expect(row.GetByRole(AriaRole.Link, new() { Name = driver.Text("Common_Copy") })).ToHaveCountAsync(0);
        page = await driver.GotoAsync($"/events/{_eventId}");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Workshop" })).ToBeVisibleAsync();
        foreach (var action in new[] { "Event_Edit", "Common_Copy", "Event_Cancel", "Res_Delete" })
        {
            await Expect(page.GetByText(driver.Text(action), new() { Exact = true })).ToHaveCountAsync(0);
        }
    }

    [Given(@"^an event that ended yesterday, a cancelled event tomorrow and a scheduled event tomorrow$")]
    [Given(@"^the same events$")]
    public async Task EndedCancelledScheduled()
    {
        await ResourcesAsync();
        await driver.CreateEventAsync("Ended event", Laser, driver.Day(-1, 8), driver.Day(-1, 10));
        await driver.CancelEventAsync(await driver.CreateEventAsync("Cancelled event", Laser, driver.Day(1, 8), driver.Day(1, 10)), Reason);
        await driver.CreateEventAsync("Scheduled event", Laser, driver.Day(1, 13), driver.Day(1, 15));
    }

    /// <summary>"Full workshop" with one place taken by "anna"; "waiting1" … wait.</summary>
    [Given(@"^a full event tomorrow with (\d+) users on the waiting list$")]
    public async Task FullWithWaiting(int waiting)
    {
        var id = await driver.CreateEventAsync(new EventInput("Full workshop", null, driver.Day(1, 13), driver.Day(1, 15), 1, null,
            await driver.AdminIdAsync(), [], new EventRegistrationInput(true)));
        await driver.CreateUserAsync("anna", [Permissions.BookResources], act: false);
        await driver.RegisterAsync("anna", id);
        for (var i = 1; i <= waiting; i++)
        {
            await driver.CreateUserAsync($"waiting{i}", [Permissions.BookResources], act: false);
            await driver.JoinWaitingListAsync($"waiting{i}", id);
        }
    }

    [Then(@"^the event shows (\d+) users on the waiting list$")]
    public async Task ShowsWaiting(int waiting) =>
        await Expect(Row(await driver.PageAsync(), "Full workshop").GetByTestId("waiting-count"))
            .ToHaveTextAsync(driver.Text("WaitingList_Count", waiting));

    [When(@"^an authorized user opens the view ""Manage""$")]
    public async Task AuthorizedOpensManage()
    {
        await driver.CreateUserAsync("authorized", [Permissions.ManageEvents]);
        await OpenAsync(Manage);
    }

    [When(@"^the user turns on ""show cancelled""$")]
    public async Task ShowCancelled() => await ShowCancelledAsync(await CurrentOrOpenManageAsync());

    [Then(@"^only the scheduled event tomorrow is listed$")]
    public async Task OnlyScheduled()
    {
        var page = await driver.PageAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Rows(page)).ToContainTextAsync("Scheduled event");
    }

    /// <summary>"Next week" is the week from the coming Monday (not today) to the following Sunday.</summary>
    [Given(@"^an event next week and an event in three weeks$")]
    public async Task NextWeekAndLater()
    {
        await ResourcesAsync();
        var monday = NextMonday();
        await driver.CreateEventAsync("Next week event", Laser, monday.AddHours(13), monday.AddHours(15));
        await driver.CreateEventAsync("Later event", Laser, monday.AddDays(14).AddHours(13), monday.AddDays(14).AddHours(15));
    }

    [Given(@"^an event that started yesterday and ends tomorrow$")]
    public async Task RunningEvent()
    {
        await ResourcesAsync();
        await driver.CreateEventAsync("Running event", Laser, driver.Day(-1, 13), driver.Day(1, 15));
    }

    [When(@"^the user sets the filter ""to"" to the end of next week$")]
    public async Task SetToEndOfNextWeek()
    {
        var to = (await CurrentOrOpenManageAsync()).GetByTestId("filter-to");
        await to.FillAsync(NextMonday().AddDays(6).ToString("d", driver.Culture));
        await to.PressAsync("Tab");
    }

    [When(@"^the user clears the filter ""from""$")]
    public async Task ClearFrom()
    {
        var page = await CurrentOrOpenManageAsync();
        var from = page.GetByTestId("filter-from");
        await from.FillAsync("");
        await from.PressAsync("Tab");
    }

    [Then(@"^only the event next week is listed$")]
    public async Task OnlyNextWeek()
    {
        var page = await driver.PageAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Rows(page)).ToContainTextAsync("Next week event");
    }

    [Then(@"^the event that ended yesterday and the scheduled event tomorrow are listed$")]
    public async Task EndedAndScheduled()
    {
        var page = await driver.PageAsync();
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await Expect(Rows(page).First).ToContainTextAsync("Ended event");
        await Expect(Rows(page).Last).ToContainTextAsync("Scheduled event");
    }

    [Then(@"^the event is listed and marked as running$")]
    public async Task ListedAndRunning()
    {
        var row = Row(await driver.PageAsync(), "Running event");
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row).ToContainTextAsync(driver.Text("Blocked_Running"));
    }

    [Then(@"^both events tomorrow are listed and the cancelled one shows its reason$")]
    public async Task BothTomorrow()
    {
        var page = await driver.PageAsync();
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await Expect(Row(page, "Scheduled event")).ToHaveCountAsync(1);
        var cancelled = Row(page, "Cancelled event");
        await Expect(cancelled).ToContainTextAsync(driver.Text("Event_StatusCancelled"));
        await Expect(cancelled).ToContainTextAsync(Reason);
    }

    /// <summary>The event is tomorrow and blocks "Laser cutter".</summary>
    [When(@"^the user enters start (\d\d):(\d\d) and end (\d\d):(\d\d)$")]
    public async Task EnterTimes(int startHour, int startMinute, int endHour, int endMinute)
    {
        await ResourcesAsync();
        var page = await OpenFormAsync("Workshop");
        _start = driver.Day(1, startHour, startMinute);
        _end = driver.Day(1, endHour, endMinute);
        await driver.SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", _start);
        await driver.SetDateTimeAsync(page, "Blocked_EndDate", "Blocked_EndTime", _end);
        await SelectAsync(page, EventResourceMode.Block, Laser);
    }

    /// <summary>Opens the new event form with start and end on the coming Monday (today if it is Monday) or the following days.</summary>
    [Given(@"^the event form shows start (\w+) (\d\d:\d\d) and end (\w+) (\d\d:\d\d)$")]
    public async Task FormShows(string startDay, string startTime, string endDay, string endTime)
    {
        var page = await OpenFormAsync("Workshop");
        await driver.SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", WeekDay(startDay, startTime));
        await driver.SetDateTimeAsync(page, "Blocked_EndDate", "Blocked_EndTime", WeekDay(endDay, endTime));
    }

    [When(@"^the user changes the (start|end) date to (\w+)$")]
    public async Task ChangesDate(string field, string day)
    {
        var page = await driver.PageAsync();
        await driver.SetDateAsync(page, field == "start" ? "Blocked_StartDate" : "Blocked_EndDate", WeekDay(day, "00:00"));
    }

    [When(@"^the user changes the (start|end) time to (\d\d:\d\d)$")]
    public async Task ChangesTime(string field, string time)
    {
        var page = await driver.PageAsync();
        var picker = page.GetByLabel(driver.Text(field == "start" ? "Blocked_StartTime" : "Blocked_EndTime"));
        await picker.FillAsync(time);
        await picker.PressAsync("Tab");
    }

    [Then(@"^the (start|end) is (\w+) (\d\d:\d\d)$")]
    public async Task FieldIs(string field, string day, string time)
    {
        var page = await driver.PageAsync();
        var at = WeekDay(day, time);
        var (dateLabel, timeLabel) = field == "start" ? ("Blocked_StartDate", "Blocked_StartTime") : ("Blocked_EndDate", "Blocked_EndTime");
        await Expect(page.GetByLabel(driver.Text(dateLabel))).ToHaveValueAsync(at.ToString("d", driver.Culture));
        await Expect(page.GetByLabel(driver.Text(timeLabel))).ToHaveValueAsync(time);
    }

    [Given(@"^an event tomorrow (\d\d):(\d\d)–(\d\d):(\d\d)$")]
    public async Task EventTomorrow(int startHour, int startMinute, int endHour, int endMinute)
    {
        await ResourcesAsync();
        _eventId = await driver.CreateEventAsync("Workshop", Laser, driver.Day(1, startHour, startMinute), driver.Day(1, endHour, endMinute));
    }

    [When(@"^an authorized user opens the event's edit page$")]
    public async Task OpensEditPage() => await OpenAsync($"/events/{_eventId}/edit");

    [Then(@"^start and end cannot be changed$")]
    public async Task PeriodReadOnly()
    {
        var page = await driver.PageAsync();
        foreach (var label in new[] { "Blocked_StartDate", "Blocked_StartTime", "Blocked_EndDate", "Blocked_EndTime" })
        {
            await Expect(page.GetByLabel(driver.Text(label))).Not.ToBeEditableAsync();
        }
    }

    [Then(@"^the form accepts both times without rounding$")]
    public async Task TimesAccepted()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByLabel(driver.Text("Blocked_StartTime"))).ToHaveValueAsync(_start.ToString("HH:mm"));
        await Expect(page.GetByLabel(driver.Text("Blocked_EndTime"))).ToHaveValueAsync(_end.ToString("HH:mm"));
        // "Accepts" includes saving: the server must not round the times either.
        await SaveAsync(page);
        // The event page after reloading shows the saved interval.
        page = await driver.GotoAsync(new Uri(page.Url).PathAndQuery);
        await Expect(page.Locator("td").Filter(new() { HasText = driver.Period(_start, _end) })).ToHaveCountAsync(1);
    }

    /// <summary>The event is tomorrow 13:00–15:00, within the opening hours of the used resource.</summary>
    [When(@"^the user adds ""([^""]+)"" to ""Uses"" and ""([^""]+)"" with (\d+) instances to ""Blocks"" with (\d+) instances$")]
    public async Task AddResources(string used, string blocked, int instances, int selected)
    {
        await driver.CreateResourceAsync(used);
        await driver.CreateResourceAsync(blocked, configure: r => r.Instances = instances);
        var page = await OpenFormAsync("Workshop");
        await driver.SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", driver.Day(1, 13));
        await driver.SetDateTimeAsync(page, "Blocked_EndDate", "Blocked_EndTime", driver.Day(1, 15));
        await SelectAsync(page, EventResourceMode.Use, used);
        await SelectAsync(page, EventResourceMode.Block, blocked);
        await page.GetByLabel(driver.Text("Event_AllInstances", instances)).UncheckAsync();
        await SlotterDriver.FillAsync(page.GetByRole(AriaRole.Spinbutton, new() { Name = driver.Text("Event_Field_Instances"), Exact = true }), selected.ToString());
        await SaveAsync(page);
    }

    [Then(@"^the event is saved using ""([^""]+)"" and blocking (\d+) of (\d+) instances of ""([^""]+)""$")]
    public async Task SavedWithInstances(string used, int selected, int instances, string blocked)
    {
        var page = await driver.GotoAsync(new Uri((await driver.PageAsync()).Url).PathAndQuery);
        var resources = $"{driver.Text("Event_Mode_Use")}: {used} · {driver.Text("Event_Mode_Block")}: {blocked} ({driver.Text("Event_InstancesOf", selected, instances)})";
        await Expect(page.Locator("td").Filter(new() { HasText = resources })).ToHaveCountAsync(1);
    }

    /// <summary>The event is tomorrow 13:00–15:00, within the opening hours of the used resource.</summary>
    [When(@"^the user adds ""([^""]+)"" with (\d+) instances to ""Uses"" with (\d+) instances? and to ""Blocks"" with (\d+) instances?$")]
    public async Task AddResourceToBoth(string resource, int instances, int used, int blocked)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.Instances = instances);
        var page = await OpenFormAsync("Workshop");
        await driver.SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", driver.Day(1, 13));
        await driver.SetDateTimeAsync(page, "Blocked_EndDate", "Blocked_EndTime", driver.Day(1, 15));
        await SelectAsync(page, EventResourceMode.Use, resource);
        await SelectAsync(page, EventResourceMode.Block, resource);
        foreach (var (testId, count) in new[] { ("instances-use", used), ("instances-block", blocked) })
        {
            var part = page.GetByTestId(testId);
            await part.GetByLabel(driver.Text("Event_AllInstances", instances)).UncheckAsync();
            await SlotterDriver.FillAsync(part.GetByRole(AriaRole.Spinbutton, new() { Name = driver.Text("Event_Field_Instances"), Exact = true }),
                count.ToString());
        }

        await SaveAsync(page);
    }

    [Then(@"^the event is saved using (\d+) of (\d+) and blocking (\d+) of (\d+) instances of ""([^""]+)""$")]
    public async Task SavedUsedAndBlocked(int used, int instances, int blocked, int instancesAgain, string resource)
    {
        var page = await driver.GotoAsync(new Uri((await driver.PageAsync()).Url).PathAndQuery);
        var text = $"{driver.Text("Event_Mode_Use")}: {resource} ({driver.Text("Event_InstancesOf", used, instances)}) · "
                   + $"{driver.Text("Event_Mode_Block")}: {resource} ({driver.Text("Event_InstancesOf", blocked, instancesAgain)})";
        await Expect(page.Locator("td").Filter(new() { HasText = text })).ToHaveCountAsync(1);
    }

    /// <summary>"anna" is registered for the event, so the copy can show that registrations are not copied.</summary>
    [Given(@"^an event ""([^""]+)"" Monday (\d\d):(\d\d)–(\d\d):(\d\d) with registration and the question ""([^""]+)""$")]
    public async Task EventWithQuestion(string name, int startHour, int startMinute, int endHour, int endMinute, string question)
    {
        await ResourcesAsync();
        _name = name;
        _question = question;
        _eventId = await driver.CreateEventAsync(new EventInput(name, null, driver.Day(0, startHour, startMinute), driver.Day(0, endHour, endMinute), null, null,
            await driver.AdminIdAsync(), [new EventResourceInput(driver.Resource(Laser), EventResourceMode.Block, null)],
            new EventRegistrationInput(true, Questions: [new EventQuestionInput(question, BookingAttributeType.Checkbox, false)])));
        await driver.CreateUserAsync("anna", [], act: false);
        await driver.RegisterAsync("anna", _eventId.Value);
    }

    /// <summary>Thursday of the current week; the clock stands on Monday.</summary>
    [When(@"^the user chooses ""copy"", sets the date to Thursday and saves$")]
    public async Task CopyToThursday()
    {
        var page = await OpenAsync(Manage);
        await Row(page, _name!).GetByRole(AriaRole.Link, new() { Name = driver.Text("Common_Copy") }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/events/new\\?copy="));
        await driver.SetDateAsync(page, "Blocked_StartDate", driver.Day(3, 0));
        await driver.SetDateAsync(page, "Blocked_EndDate", driver.Day(3, 0));

        await SaveAsync(page);
    }

    [Then(@"^a second event exists Thursday (\d\d):(\d\d)–(\d\d):(\d\d) with the same question and no registrations, and the first is unchanged$")]
    public async Task CopyExists(int startHour, int startMinute, int endHour, int endMinute)
    {
        var page = await driver.GotoAsync(Manage);
        await Expect(Row(page, _name!)).ToHaveCountAsync(2);
        var first = Row(page, driver.Period(driver.Day(0, startHour, startMinute), driver.Day(0, endHour, endMinute)));
        var copy = Row(page, driver.Period(driver.Day(3, startHour, startMinute), driver.Day(3, endHour, endMinute)));
        await Expect(Registered(first)).ToHaveTextAsync("1");
        await Expect(Registered(copy)).ToHaveTextAsync("0");
        await copy.GetByRole(AriaRole.Link, new() { Name = _name }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/events/\\d+$"));
        Assert.NotEqual($"/events/{_eventId}", new Uri(page.Url).AbsolutePath);
        page = await driver.GotoAsync(new Uri(page.Url).AbsolutePath + "/edit");
        await Expect(page.GetByLabel(driver.Text("Event_Question_Label"))).ToHaveValueAsync(_question!);
    }

    /// <summary>A booking of "Laser cutter" tomorrow 13:00–14:00; the user enters an event blocking it 12:00–15:00 and saves.</summary>
    [Given(@"^the dialog lists one booking$")]
    public async Task DialogListsOneBooking()
    {
        await ResourcesAsync();
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync("jdoe", Laser, driver.Day(1, 13), driver.Day(1, 14));
        var page = await OpenFormAsync("Workshop");
        await driver.SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", driver.Day(1, 12));
        await driver.SetDateTimeAsync(page, "Blocked_EndDate", "Blocked_EndTime", driver.Day(1, 15));
        await SelectAsync(page, EventResourceMode.Block, Laser);
        await page.GetByTestId("save").ClickAsync();
        var conflicts = SlotterDriver.Conflicts(page);
        await Expect(conflicts.Locator("tbody tr")).ToHaveCountAsync(1);
        await Expect(conflicts.Locator("tbody tr")).ToContainTextAsync("jdoe");
    }

    /// <summary>Aborts the conflict panel of the event form.</summary>
    [When(@"^the user aborts$")]
    public async Task Abort() =>
        await (await driver.PageAsync()).GetByRole(AriaRole.Button, new() { Name = driver.Text("Blocked_Conflicts_Abort"), Exact = true }).ClickAsync();

    [Then(@"^neither the event nor the booking changes$")]
    public async Task NothingChanged()
    {
        var page = await driver.PageAsync();
        await Expect(SlotterDriver.Conflicts(page)).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync(new Regex("/events/new"));
        page = await driver.GotoAsync(Manage);
        await Expect(page.GetByText(driver.Text("Event_List_Empty"))).ToBeVisibleAsync();
        page = await driver.GotoAsync($"/bookings/{_bookingId}");
        await Expect(page.GetByText(Laser).First).ToBeVisibleAsync();
        // An active booking still offers cancelling.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel") })).ToBeVisibleAsync();
    }

    [When(@"^the user chooses ""cancel"" for an event, enters ""([^""]+)"" and confirms$")]
    public async Task CancelFromList(string reason)
    {
        await ResourcesAsync();
        await driver.CreateEventAsync("Workshop", Laser, driver.Day(1, 8), driver.Day(1, 10));
        var page = await OpenAsync(Manage);
        await Row(page, "Workshop").GetByRole(AriaRole.Button, new() { Name = driver.Text("Event_Cancel") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await SlotterDriver.FillAsync(dialog.GetByLabel(driver.Text("Event_Field_CancellationReason")), reason);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("Event_Cancel_Confirm"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(page.GetByText(driver.Text("Event_Cancelled"), new() { Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^the event is listed as cancelled only with ""show cancelled"" on$")]
    public async Task ListedAsCancelled()
    {
        var page = await driver.GotoAsync(Manage);
        await Expect(page.GetByText(driver.Text("Event_List_Empty"))).ToBeVisibleAsync();
        await ShowCancelledAsync(page);
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Row(page, "Workshop")).ToContainTextAsync(driver.Text("Event_StatusCancelled"));
    }

    [Given(@"^a history entry where the event blocked (\d+) instances of ""([^""]+)"" before and all instances after$")]
    public async Task ResourceChange(int before, string resource)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.Instances = before + 2);
        var input = new EventInput("Workshop", null, driver.Day(1, 8), driver.Day(1, 10), null, null, await driver.AdminIdAsync(),
            [new EventResourceInput(driver.Resource(resource), EventResourceMode.Block, before)]);
        _eventId = await driver.CreateEventAsync(input);
        await driver.ChangeEventAsync(_eventId.Value, input with { Resources = [new EventResourceInput(driver.Resource(resource), EventResourceMode.Block, null)] });
    }

    [When(@"^the user selects the entry$")]
    public async Task SelectChange()
    {
        var page = await OpenAsync($"/events/{_eventId}");
        await SelectEntryAsync(page, driver.Text("Event_History_Changed", driver.Text("Event_Field_Resources")));
    }

    [Then(@"^""− ([^""]+)"" is shown as removed and ""\+ ([^""]+)"" as added$")]
    public async Task DiffShown(string removed, string added)
    {
        var history = (await driver.PageAsync()).GetByTestId("event-history");
        await Expect(history.Locator(".diff .removed")).ToHaveTextAsync(new Regex("^−\\s+" + Regex.Escape(removed) + "$"));
        await Expect(history.Locator(".diff .added")).ToHaveTextAsync(new Regex("^\\+\\s+" + Regex.Escape(added) + "$"));
    }

    [Given(@"^the event was cancelled with reason ""([^""]+)""$")]
    public async Task EventCancelled(string reason)
    {
        await ResourcesAsync();
        _eventId = await driver.CreateEventAsync("Workshop", Laser, driver.Day(1, 8), driver.Day(1, 10));
        await driver.CancelEventAsync(_eventId.Value, reason);
    }

    [When(@"^the user opens the event and selects the entry ""cancelled""$")]
    public async Task SelectCancelled()
    {
        var page = await OpenAsync($"/events/{_eventId}");
        await SelectEntryAsync(page, driver.Text("Event_History_Cancelled"));
    }

    /// <summary>The event starts Friday with minimum 4, deadline 2 days and no participants; the check runs Wednesday 14:00.</summary>
    [Given(@"^the event was cancelled automatically because the minimum was not reached$")]
    public async Task CancelledAutomatically()
    {
        _eventId = await driver.CreateEventAsync(new EventInput("Workshop", null, driver.Day(4, 14), driver.Day(4, 16), 10, null,
            await driver.AdminIdAsync(), [], new EventRegistrationInput(true, MinimumParticipants: 4, MinimumLead: new EventLead(2, TimeUnit.Days))));
        driver.Server.SetLocal(driver.Day(2, 14));
        Assert.Equal(1, await driver.WithAsync<EventService, int>(s => s.CancelBelowMinimumAsync()));
    }

    [When(@"^the user opens the event$")]
    public async Task OpensEvent() => await OpenAsync($"/events/{_eventId}");

    [Then(@"^the entry ""cancelled"" shows ""automatic"" as acting user$")]
    public async Task AutomaticActor()
    {
        var entry = (await driver.PageAsync()).GetByTestId("event-history").Locator(".mud-expand-panel-header")
            .Filter(new() { HasText = driver.Text("Event_History_Cancelled") });
        await Expect(entry).ToContainTextAsync($"· {driver.Text("Event_History_Automatic")} ·");
    }

    /// <summary>The first event starts earlier, so the default order by start lists it first.</summary>
    [Given(@"^upcoming events ""([^""]+)"" and ""([^""]+)""$")]
    public async Task UpcomingEvents(string first, string second)
    {
        await ResourcesAsync();
        await driver.CreateEventAsync(first, Laser, driver.Day(1, 8), driver.Day(1, 10));
        await driver.CreateEventAsync(second, Laser, driver.Day(2, 8), driver.Day(2, 10));
    }

    [When(@"^the user sorts the view ""Manage"" by name$")]
    public async Task SortByName()
    {
        var page = await OpenAsync(Manage);
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await ListSteps.SortAsync(page, driver.Text("Event_Field_Name"), "ascending");
    }

    /// <summary>First row of the "Manage" view.</summary>
    [Then(@"^""([^""]+)"" is listed first$")]
    public async Task ListedFirst(string name) =>
        await Expect(Rows(await driver.PageAsync()).First.Locator($"td[data-label='{driver.Text("Event_Field_Name")}']")).ToContainTextAsync(name);

    private async Task<IPage> OpenAsync(string path)
    {
        await driver.ActAsync();
        return await driver.GotoAsync(path);
    }

    private async Task<IPage> CurrentOrOpenManageAsync()
    {
        var page = await driver.PageAsync();
        return new Uri(page.Url).PathAndQuery == Manage ? page : await OpenAsync(Manage);
    }

    /// <summary>The first Monday after today.</summary>
    private DateTime NextMonday() => driver.Day(((int)DayOfWeek.Monday - (int)driver.Server.Today.DayOfWeek + 6) % 7 + 1, 0);

    /// <summary><paramref name="day"/> of the week that starts on the coming Monday, at <paramref name="time"/>.</summary>
    private DateTime WeekDay(string day, string time)
    {
        var monday = ((int)DayOfWeek.Monday - (int)driver.Server.Today.DayOfWeek + 7) % 7;
        var offset = ((int)Enum.Parse<DayOfWeek>(day) - (int)DayOfWeek.Monday + 7) % 7;
        return driver.Day(monday + offset, 0) + TimeSpan.Parse(time);
    }

    /// <summary>Opens the new event form and enters <paramref name="name"/>; the acting user is preset as responsible.</summary>
    private async Task<IPage> OpenFormAsync(string name)
    {
        var page = await OpenAsync("/events/new");
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Event_Field_Name")), name);
        return page;
    }

    private async Task SaveAsync(IPage page)
    {
        await page.GetByTestId("save").ClickAsync();
        await Expect(page.GetByText(driver.Text("Event_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/events/\\d+$"));
    }

    private async Task ShowCancelledAsync(IPage page)
    {
        await page.GetByLabel(driver.Text("Event_Filter_ShowCancelled")).CheckAsync();
        await Expect(page.GetByLabel(driver.Text("Event_Filter_ShowCancelled"))).ToBeCheckedAsync();
    }

    private async Task SelectAsync(IPage page, EventResourceMode mode, string resource)
    {
        await page.GetByTestId($"resources-{mode.ToString().ToLowerInvariant()}").ClickAsync();
        var option = page.GetByRole(AriaRole.Option, new() { Name = resource, Exact = true });
        await option.ClickAsync();
        // Close the list only after the server rendered the choice; an Escape during that render can be lost and leave the list over
        // the next field.
        await Expect(option).ToHaveAttributeAsync("aria-selected", "true");
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator(".mud-popover-open")).ToHaveCountAsync(0);
    }

    private async Task SelectEntryAsync(IPage page, string title)
    {
        var history = page.GetByTestId("event-history");
        await history.Locator(".mud-expand-panel-header").Filter(new() { HasText = title }).ClickAsync();
    }



    private ILocator Registered(ILocator row) => row.Locator($"td[data-label='{driver.Text("Event_Field_Registered")}']");



    private static ILocator Rows(IPage page) => page.Locator("[data-testid=events] tbody tr");

    private static ILocator Row(IPage page, string text) => Rows(page).Filter(new() { HasText = text });

    private async Task ResourcesAsync()
    {
        if (!driver.ResourceNames.Contains(Laser))
        {
            await driver.CreateResourceAsync(Laser);
        }
    }
}

/// <summary>
/// "Cancelled event" only: the step looks in the event history. A class without a class-level scope, because a method's scenario scope
/// in a feature-scoped class would not narrow the binding.
/// </summary>
[Binding]
public sealed class CancelledEventSteps(SlotterDriver driver)
{
    [Then(@"^""([^""]+)"" is shown$")]
    [Scope(Feature = "event-management-ui", Scenario = "Cancelled event")]
    public async Task ReasonShownInHistory(string text) =>
        await Expect((await driver.PageAsync()).GetByTestId("event-history").GetByText(text, new() { Exact = true })).ToBeVisibleAsync();
}
