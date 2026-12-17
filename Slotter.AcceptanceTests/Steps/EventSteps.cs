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

    [Then(@"^the events overview is shown without management functions$")]
    public async Task OverviewWithoutManagement()
    {
        var page = await driver.PageAsync();
        await driver.ExpectNoAccessDeniedAsync();
        await Expect(page.GetByRole(AriaRole.Tab, new() { Name = driver.Text("Event_Tab_Upcoming") })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Tab, new() { Name = driver.Text("Event_Tab_Manage") })).ToHaveCountAsync(0);
        await Expect(page.GetByText(driver.Text("Event_List_New"))).ToHaveCountAsync(0);
    }

    [Given(@"^an event that ended yesterday, a cancelled event tomorrow and a scheduled event tomorrow$")]
    [Given(@"^the same events$")]
    public async Task EndedCancelledScheduled()
    {
        await ResourcesAsync();
        await driver.CreateEventAsync("Ended event", Laser, Day(-1, 8), Day(-1, 10));
        await driver.CancelEventAsync(await driver.CreateEventAsync("Cancelled event", Laser, Day(1, 8), Day(1, 10)), Reason);
        await driver.CreateEventAsync("Scheduled event", Laser, Day(1, 13), Day(1, 15));
    }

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
        await SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", Day(1, startHour, startMinute));
        await SetDateTimeAsync(page, "Blocked_EndDate", "Blocked_EndTime", Day(1, endHour, endMinute));
        await SelectAsync(page, EventResourceMode.Block, Laser);
    }

    [Then(@"^the form accepts both times without rounding$")]
    public async Task TimesAccepted()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByLabel(driver.Text("Blocked_StartTime"))).ToHaveValueAsync("09:45");
        await Expect(page.GetByLabel(driver.Text("Blocked_EndTime"))).ToHaveValueAsync("11:15");
        await SaveAsync(page);
        // The event page after reloading shows the saved interval.
        page = await driver.GotoAsync(new Uri(page.Url).PathAndQuery);
        await Expect(page.Locator("td").Filter(new() { HasText = Period(Day(1, 9, 45), Day(1, 11, 15)) })).ToHaveCountAsync(1);
    }

    /// <summary>The event is tomorrow 13:00–15:00, within the opening hours of the used resource.</summary>
    [When(@"^the user adds ""([^""]+)"" to ""Uses"" and ""([^""]+)"" with (\d+) instances to ""Blocks"" with (\d+) instances$")]
    public async Task AddResources(string used, string blocked, int instances, int selected)
    {
        await driver.CreateResourceAsync(used);
        await driver.CreateResourceAsync(blocked, configure: r => r.Instances = instances);
        var page = await OpenFormAsync("Workshop");
        await SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", Day(1, 13));
        await SetDateTimeAsync(page, "Blocked_EndDate", "Blocked_EndTime", Day(1, 15));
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

    /// <summary>"anna" is registered for the event, so the copy can show that registrations are not copied.</summary>
    [Given(@"^an event ""([^""]+)"" Monday (\d\d):(\d\d)–(\d\d):(\d\d) with registration and the question ""([^""]+)""$")]
    public async Task EventWithQuestion(string name, int startHour, int startMinute, int endHour, int endMinute, string question)
    {
        await ResourcesAsync();
        _name = name;
        _eventId = await driver.CreateEventAsync(new EventInput(name, null, Day(0, startHour, startMinute), Day(0, endHour, endMinute), null, null,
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
        foreach (var field in new[] { "Blocked_StartDate", "Blocked_EndDate" })
        {
            var input = page.GetByLabel(driver.Text(field));
            await input.FillAsync(Day(3, 0).ToString("d", driver.Culture));
            await input.PressAsync("Tab");
        }

        await SaveAsync(page);
    }

    [Then(@"^a second event exists Thursday (\d\d):(\d\d)–(\d\d):(\d\d) with the same question and no registrations, and the first is unchanged$")]
    public async Task CopyExists(int startHour, int startMinute, int endHour, int endMinute)
    {
        var page = await driver.GotoAsync(Manage);
        await Expect(Row(page, _name!)).ToHaveCountAsync(2);
        var first = Row(page, Period(Day(0, startHour, startMinute), Day(0, endHour, endMinute)));
        var copy = Row(page, Period(Day(3, startHour, startMinute), Day(3, endHour, endMinute)));
        await Expect(Registered(first)).ToHaveTextAsync("1");
        await Expect(Registered(copy)).ToHaveTextAsync("0");
        await copy.GetByRole(AriaRole.Link, new() { Name = _name }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/events/\\d+$"));
        Assert.NotEqual($"/events/{_eventId}", new Uri(page.Url).AbsolutePath);
        page = await driver.GotoAsync(new Uri(page.Url).AbsolutePath + "/edit");
        await Expect(page.GetByLabel(driver.Text("Event_Question_Label"))).ToHaveValueAsync("I passed the online quiz");
    }

    /// <summary>A booking of "Laser cutter" tomorrow 13:00–14:00; the user enters an event blocking it 12:00–15:00 and saves.</summary>
    [Given(@"^the dialog lists one booking$")]
    public async Task DialogListsOneBooking()
    {
        await ResourcesAsync();
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync("jdoe", Laser, Day(1, 13), Day(1, 14));
        var page = await OpenFormAsync("Workshop");
        await SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", Day(1, 12));
        await SetDateTimeAsync(page, "Blocked_EndDate", "Blocked_EndTime", Day(1, 15));
        await SelectAsync(page, EventResourceMode.Block, Laser);
        await page.GetByTestId("save").ClickAsync();
        var conflicts = Conflicts(page);
        await Expect(conflicts.Locator("tbody tr")).ToHaveCountAsync(1);
        await Expect(conflicts.Locator("tbody tr")).ToContainTextAsync("jdoe");
    }

    [When(@"^the user aborts$")]
    public async Task Abort() =>
        await (await driver.PageAsync()).GetByRole(AriaRole.Button, new() { Name = driver.Text("Blocked_Conflicts_Abort"), Exact = true }).ClickAsync();

    [Then(@"^neither the event nor the booking changes$")]
    public async Task NothingChanged()
    {
        var page = await driver.PageAsync();
        await Expect(Conflicts(page)).ToHaveCountAsync(0);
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
        await driver.CreateEventAsync("Workshop", Laser, Day(1, 8), Day(1, 10));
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
        var input = new EventInput("Workshop", null, Day(1, 8), Day(1, 10), null, null, await driver.AdminIdAsync(),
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
        _eventId = await driver.CreateEventAsync("Workshop", Laser, Day(1, 8), Day(1, 10));
        await driver.CancelEventAsync(_eventId.Value, reason);
    }

    [When(@"^the user opens the event and selects the entry ""cancelled""$")]
    public async Task SelectCancelled()
    {
        var page = await OpenAsync($"/events/{_eventId}");
        await SelectEntryAsync(page, driver.Text("Event_History_Cancelled"));
    }

    [Then(@"^""([^""]+)"" is shown$")]
    public async Task ReasonShown(string text) =>
        await Expect((await driver.PageAsync()).GetByTestId("event-history").GetByText(text, new() { Exact = true })).ToBeVisibleAsync();

    /// <summary>The first event starts earlier, so the default order by start lists it first.</summary>
    [Given(@"^upcoming events ""([^""]+)"" and ""([^""]+)""$")]
    public async Task UpcomingEvents(string first, string second)
    {
        await ResourcesAsync();
        await driver.CreateEventAsync(first, Laser, Day(1, 8), Day(1, 10));
        await driver.CreateEventAsync(second, Laser, Day(2, 8), Day(2, 10));
    }

    [When(@"^the user sorts the view ""Manage"" by name$")]
    public async Task SortByName()
    {
        var page = await OpenAsync(Manage);
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await ListSteps.SortAsync(page, driver.Text("Event_Field_Name"), "ascending");
    }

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
        await page.GetByRole(AriaRole.Option, new() { Name = resource, Exact = true }).ClickAsync();
        await page.Keyboard.PressAsync("Escape");
    }

    private async Task SelectEntryAsync(IPage page, string title)
    {
        var history = page.GetByTestId("event-history");
        await history.Locator(".mud-expand-panel-header").Filter(new() { HasText = title }).ClickAsync();
    }

    private async Task SetDateTimeAsync(IPage page, string dateLabel, string timeLabel, DateTime at)
    {
        var date = page.GetByLabel(driver.Text(dateLabel));
        await date.FillAsync(at.ToString("d", driver.Culture));
        await date.PressAsync("Tab");
        var time = page.GetByLabel(driver.Text(timeLabel));
        await time.FillAsync(at.ToString("HH:mm"));
        await time.PressAsync("Tab");
    }

    private ILocator Conflicts(IPage page) =>
        page.Locator(".mud-paper").Filter(new() { Has = page.GetByText(driver.Text("Blocked_Conflicts_Title"), new() { Exact = true }) });

    private ILocator Registered(ILocator row) => row.Locator($"td[data-label='{driver.Text("Event_Field_Registered")}']");

    /// <summary>The period as the app shows it in the UI language.</summary>
    private string Period(DateTime start, DateTime end)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = driver.Culture;
        try
        {
            return BookingFormat.Interval(start, end);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    private DateTime Day(int offset, int hour, int minute = 0) => driver.Server.Today.AddDays(offset).AddHours(hour).AddMinutes(minute);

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
