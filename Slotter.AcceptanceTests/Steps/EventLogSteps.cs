using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.EventLog;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Event log page. Steps arrange events by doing what records them (role changes) or by recording them with the clock set back. Sign-ins
/// of the test users are recorded as well and may show between them.
/// </summary>
[Binding]
[Scope(Feature = "event-log-ui")]
public sealed class EventLogSteps(SlotterDriver driver)
{
    private int _count;
    private string? _actor;
    private string? _member;
    private string? _signedIn;

    /// <summary>Subjects of the arranged events the range and level filter must show.</summary>
    private readonly List<string> _expected = [];

    [Given(@"^(\d+) events$")]
    public async Task Events(int count)
    {
        _count = count;
        var start = driver.Server.Today.AddMonths(-1);
        for (var i = 1; i <= count; i++)
        {
            await driver.RecordEventAsync(start.AddMinutes(i), SignIn($"user{i}"));
        }
    }

    [Given(@"^""(\w+)"" added ""(\w+)"" to a role and ""(\w+)"" signed in$")]
    public async Task AddedAndSignedIn(string actor, string member, string signedIn)
    {
        (_actor, _member, _signedIn) = (actor, member, signedIn);
        await driver.CreateUserAsync(actor, [Permissions.ManageRoleMembers]);
        await driver.CreateUserAsync(member, []);
        await driver.CreateRoleAsync("Tutor", []);
        await driver.AddToRoleAsAsync(actor, member, "Tutor");
        await driver.RecordEventAsync(driver.Server.Today.AddHours(8), SignIn(signedIn, driver.User(signedIn).Id));
        driver.Actor = null;
    }

    [When(@"^a member of Administrator opens the event log page$")]
    public async Task AdministratorOpens()
    {
        await driver.ActAsAdministratorAsync();
        await OpenAsync();
    }

    [When(@"^the page opens$")]
    public Task PageOpens() => OpenAsync();

    [When(@"^a user with language German views a ""member added"" event$")]
    public async Task GermanMemberAdded()
    {
        driver.Locale = "de-DE";
        await driver.CreateRoleAsync("Student assistant", [Permissions.ManageOpeningHours], "jdoe");
        driver.Actor = null;
        await OpenAsync();
    }

    [When(@"^the list is filtered by user ""(\w+)""$")]
    public async Task FilterByUser(string userName)
    {
        var page = await OpenAsync();
        await page.GetByLabel(driver.Text("EventLog_Filter_User")).FillAsync(userName);
        await page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^" + userName + @"\b") }).ClickAsync();
    }

    /// <summary>
    /// Events of every level at noon on each day from the day before <c>from</c> to the day after <c>to</c>, plus events at 00:30 local
    /// time on <c>from</c> (shown) and on the day after <c>to</c> (not shown). In Europe/Berlin 00:30 is 23:30 UTC of the day before, so a
    /// filter that compares UTC dates fails.
    /// </summary>
    [When(@"^the list is filtered from (\d{4})-(\d{2})-(\d{2}) to (\d{4})-(\d{2})-(\d{2}) and minimum level (\w+)$")]
    public async Task FilterByRangeAndLevel(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay, string level)
    {
        var from = new DateTime(fromYear, fromMonth, fromDay);
        var to = new DateTime(toYear, toMonth, toDay);
        var minimum = Enum.Parse<EventLevel>(level);
        List<DateTime> times = [from.AddMinutes(30), to.AddDays(1).AddMinutes(30)];
        for (var day = from.AddDays(-1); day <= to.AddDays(1); day = day.AddDays(1))
        {
            times.Add(day.AddHours(12));
        }

        foreach (var at in times)
        {
            foreach (var eventLevel in new[] { EventLevel.Information, EventLevel.Warning, EventLevel.Error })
            {
                var subject = $"{at:MMdd-HHmm}-{eventLevel}";
                await driver.RecordEventAsync(at, new EventRecord(eventLevel, EventCategory.Authentication, EventTypes.Authentication.SignInFailed,
                    Subject: new EventSubject(SubjectTypes.EmailAddress, subject, subject),
                    Details: new Dictionary<string, string> { [EventDetailKeys.UserName] = subject, [EventDetailKeys.Method] = "Password", [EventDetailKeys.Reason] = "InvalidPassword" }));
                if (eventLevel >= minimum && at >= from && at < to.AddDays(1))
                {
                    _expected.Add(subject);
                }
            }
        }

        var page = await OpenAsync();
        await PickRangeAsync(page, DateOnly.FromDateTime(from), DateOnly.FromDateTime(to));
        await SelectLevelAsync(page, minimum);
    }

    /// <summary>The test data has no error, so minimum level Error matches nothing.</summary>
    [When(@"^no event matches the filters$")]
    public async Task NoMatch()
    {
        var page = await OpenAsync();
        await Expect(EntryRows(page).First).ToBeVisibleAsync();
        await SelectLevelAsync(page, EventLevel.Error);
    }

    /// <summary>Role "Tutor" first holds "Book resources", then "View bookings".</summary>
    [When(@"^the user expands a ""role permissions changed"" entry$")]
    public async Task Expand()
    {
        await driver.CreateRoleAsync("Tutor", [Permissions.BookResources]);
        await driver.SetRolePermissionsAsync("Tutor", [Permissions.ViewBookings]);
        var page = await OpenAsync();
        var row = EntryRows(page).Filter(new() { HasText = Template("Event_Roles_PermissionsChanged", ("Actor", SlotterDriver.AdminName), ("Subject", "Tutor")) });
        await row.GetByRole(AriaRole.Button, new() { Name = driver.Text("EventLog_ShowDetails") }).ClickAsync();
    }

    [Then(@"^the event list is shown$")]
    public async Task ListShown()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = driver.Text("EventLog_Title"), Exact = true })).ToBeVisibleAsync();
        await Expect(EntryRows(page).Filter(new() { HasText = SlotterDriver.AdminName }).First).ToBeVisibleAsync();
    }

    [Then(@"^the (\d+) newest events are shown and paging offers (\d+) pages$")]
    public async Task NewestShown(int count, int pages)
    {
        var page = await driver.PageAsync();
        await Expect(EntryRows(page)).ToHaveCountAsync(count);
        await Expect(EntryRows(page).Filter(new() { HasTextRegex = new Regex($@"\buser{_count}\b") })).ToHaveCountAsync(1);
        await Expect(EntryRows(page).Filter(new() { HasTextRegex = new Regex(@"\buser1\b") })).ToHaveCountAsync(0);
        var info = page.Locator(".mud-table-pagination-caption");
        await Expect(info).ToContainTextAsync($"1-{count} of");
        // The total also counts the sign-ins and account events of the test users, a handful, so it is read from the caption.
        var total = int.Parse(Regex.Match(await info.InnerTextAsync(), @"of (\d+)").Groups[1].Value);
        Assert.Equal(pages, (total + count - 1) / count);
    }

    [Then(@"^the event text is German and contains the role and user names$")]
    public async Task GermanText()
    {
        var expected = Template("Event_Roles_MemberAdded", ("Actor", SlotterDriver.AdminName), ("Subject", "jdoe"), ("Role", "Student assistant"));
        Assert.Contains("hinzugefügt", expected);
        await Expect(EntryRows(await driver.PageAsync()).GetByText(expected, new() { Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>Creating the member's account is recorded too; every row shown must concern the member, only one the actor.</summary>
    [Then(@"^both events are shown$")]
    public async Task BothShown()
    {
        var rows = EntryRows(await driver.PageAsync());
        await Expect(rows.Filter(new() { HasNotText = _member })).ToHaveCountAsync(0);
        await Expect(rows.Filter(new() { HasTextRegex = new Regex($@"\b{_actor}\b") })).ToHaveCountAsync(1);
        await Expect(rows.Filter(new() { HasText = Template("Event_Roles_MemberAdded", ("Actor", _actor!), ("Subject", _member!), ("Role", "Tutor")) })).ToHaveCountAsync(1);
        await Expect(rows.Filter(new() { HasTextRegex = TemplateRegex("Event_Authentication_SignInSucceeded", ("UserName", _signedIn!)) })).ToHaveCountAsync(1);
    }

    [Then(@"^only Warning and Error events from 1 to 2 December \(local time\) are shown$")]
    public async Task OnlyWarningsInRange()
    {
        var rows = EntryRows(await driver.PageAsync());
        await Expect(rows).ToHaveCountAsync(_expected.Count);
        foreach (var subject in _expected)
        {
            await Expect(rows.Filter(new() { HasText = subject })).ToHaveCountAsync(1);
        }
    }

    [Then(@"^a ""no events"" message is shown$")]
    public async Task NoEvents()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("EventLog_Empty"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(EntryRows(page)).ToHaveCountAsync(0);
    }

    [Then(@"^the added and removed permissions are shown$")]
    public async Task PermissionsShown()
    {
        var details = (await driver.PageAsync()).Locator("tbody tbody");
        await Expect(details.Locator("tr").Filter(new() { HasText = driver.Text("EventDetail_AddedPermissions") })).ToContainTextAsync("View bookings");
        await Expect(details.Locator("tr").Filter(new() { HasText = driver.Text("EventDetail_RemovedPermissions") })).ToContainTextAsync("Book resources");
    }

    private static EventRecord SignIn(string userName, string? userId = null) =>
        new(EventLevel.Information, EventCategory.Authentication, EventTypes.Authentication.SignInSucceeded,
            new EventActor(userId, userName), new EventSubject(SubjectTypes.User, userId ?? userName, userName),
            new Dictionary<string, string> { [EventDetailKeys.UserName] = userName, [EventDetailKeys.Method] = "Password" });

    /// <summary>The event text template in the UI language with its placeholders filled.</summary>
    private string Template(string key, params (string Name, string Value)[] values) =>
        values.Aggregate(driver.Text(key), (text, value) => text.Replace("{" + value.Name + "}", value.Value));

    /// <summary>The template as a pattern: given placeholders filled, the others match anything.</summary>
    private Regex TemplateRegex(string key, params (string Name, string Value)[] values) =>
        new(Regex.Replace(Regex.Escape(Template(key, values)), @"\\\{\w+}", ".*"));

    /// <summary>Rows of entries: they have a details button.</summary>
    private ILocator EntryRows(IPage page) =>
        page.Locator("tbody tr").Filter(new() { Has = page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex($"^({Regex.Escape(driver.Text("EventLog_ShowDetails"))}|{Regex.Escape(driver.Text("EventLog_HideDetails"))})$") }) });

    private async Task<IPage> OpenAsync()
    {
        await driver.ActAsync();
        return await driver.GotoAsync("/event-log");
    }

    private async Task SelectLevelAsync(IPage page, EventLevel level)
    {
        await page.Locator(".mud-select").Filter(new() { Has = page.GetByLabel(driver.Text("EventLog_Filter_MinLevel")) }).First.ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = driver.Text($"EventLevel_{level}"), Exact = true }).ClickAsync();
    }

    /// <summary>Picks the range in the date range picker: year, month, then the two days.</summary>
    /// <summary>Picks both days in the month of <paramref name="from"/>.</summary>
    private async Task PickRangeAsync(IPage page, DateOnly from, DateOnly to)
    {
        if (from.Year != to.Year || from.Month != to.Month)
        {
            throw new NotSupportedException("The range must lie in one month.");
        }

        await page.Locator(".mud-picker").Filter(new() { HasText = driver.Text("EventLog_Filter_Period") }).Locator("input").First.ClickAsync();
        var picker = page.Locator(".mud-picker-content").First;
        await picker.Locator(".mud-picker-calendar-header-transition").First.ClickAsync();
        await picker.Locator(".mud-picker-month-container").WaitForAsync();
        await picker.Locator(".mud-picker-calendar-header-transition").First.ClickAsync();
        await picker.GetByText(from.Year.ToString(), new() { Exact = true }).ClickAsync();
        await picker.Locator(".mud-picker-month").Nth(from.Month - 1).ClickAsync();
        await picker.Locator("button.mud-picker-calendar-day:not(.mud-hidden)").GetByText(from.Day.ToString(), new() { Exact = true }).First.ClickAsync();
        await picker.Locator("button.mud-picker-calendar-day:not(.mud-hidden)").GetByText(to.Day.ToString(), new() { Exact = true }).First.ClickAsync();
        await page.Keyboard.PressAsync("Escape");
    }
}
