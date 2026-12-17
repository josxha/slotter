using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Blocked time pages. Blocked times a step arranges without a time are tomorrow 08:00–10:00 on "Laser cutter"; the reason names them.
/// Group "3D printing" holds "Prusa MK4" and "Ultimaker", group "Laser" holds "Laser cutter".
/// </summary>
[Binding]
[Scope(Feature = "blocked-time-management-ui")]
public sealed class BlockedTimeSteps(SlotterDriver driver)
{
    private const string Laser = "Laser cutter";
    private int? _bookingId;
    private string? _reason;

    /// <summary>Resources per group, as <see cref="ResourcesAsync"/> arranges them.</summary>
    private static readonly Dictionary<string, string[]> Groups = new()
    {
        ["3D printing"] = ["Prusa MK4", "Ultimaker"],
        ["Laser"] = [Laser],
    };

    [Given(@"^a blocked time that ended yesterday and one that starts tomorrow$")]
    public async Task EndedAndUpcoming()
    {
        await ResourcesAsync();
        await driver.CreateBlockedTimeAsync([Laser], Day(-1, 8), Day(-1, 10), "Yesterday");
        await driver.CreateBlockedTimeAsync([Laser], Day(1, 8), Day(1, 10), "Tomorrow");
    }

    [Given(@"^blocked times for ""([^""]+)"" \(group ""([^""]+)""\) and ""([^""]+)"" \(group ""([^""]+)""\)$")]
    public async Task BlockedTimesForGroups(string first, string firstGroup, string second, string secondGroup)
    {
        await ResourceAsync(first, firstGroup);
        await ResourceAsync(second, secondGroup);
        await driver.CreateBlockedTimeAsync([first], Day(1, 8), Day(1, 10), $"Block {first}");
        await driver.CreateBlockedTimeAsync([second], Day(1, 8), Day(1, 10), $"Block {second}");
    }

    [Given(@"^the event ""([^""]+)"" occupies ""([^""]+)"" tomorrow$")]
    public async Task EventTomorrow(string name, string resource)
    {
        await ResourcesAsync();
        await driver.CreateEventAsync(name, resource, Day(1, 8), Day(1, 10));
    }

    /// <summary>Today 08:00–12:00 on "Laser cutter"; the clock stands at 09:00.</summary>
    [Given(@"^the event ""([^""]+)"" is running$")]
    public async Task EventRunning(string name)
    {
        await ResourcesAsync();
        await driver.CreateEventAsync(name, Laser, Day(0, 8), Day(0, 12));
    }

    /// <summary>A booking of "Laser cutter" tomorrow 13:00–14:00; the user enters a blocked time 12:00–15:00 and saves.</summary>
    [Given(@"^the dialog lists one booking$")]
    public async Task DialogListsOneBooking()
    {
        await ResourcesAsync();
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync("jdoe", Laser, Day(1, 13), Day(1, 14));
        var page = await OpenAsync("/blocked-times/new");
        await SelectResourceAsync(page, Laser);
        await SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", Day(1, 12));
        await page.GetByLabel(driver.Text("Blocked_OpenEnd")).UncheckAsync();
        await SetDateTimeAsync(page, "Blocked_EndDate", "Blocked_EndTime", Day(1, 15));
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Blocked_Field_Reason")), "Maintenance");
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();
        var conflicts = page.Locator(".mud-paper").Filter(new() { Has = page.GetByText(driver.Text("Blocked_Conflicts_Title"), new() { Exact = true }) });
        await Expect(conflicts.Locator("tbody tr")).ToHaveCountAsync(1);
        await Expect(conflicts.Locator("tbody tr")).ToContainTextAsync("jdoe");
    }

    [Given(@"^a blocked time ""([^""]+)"" for ""([^""]+)"" on Monday (\d\d):(\d\d)–(\d\d):(\d\d)$")]
    public async Task BlockedTimeOnMonday(string reason, string resource, int startHour, int startMinute, int endHour, int endMinute)
    {
        await ResourcesAsync();
        _reason = reason;
        await driver.CreateBlockedTimeAsync([resource], Day(0, startHour, startMinute), Day(0, endHour, endMinute), reason);
    }

    [Given(@"^blocked times with reasons ((?:""[^""]+""(?:, | and )?)+)$")]
    public async Task BlockedTimesWithReasons(string reasons)
    {
        await ResourcesAsync();
        foreach (var reason in Patterns.Quoted(reasons))
        {
            await driver.CreateBlockedTimeAsync([Laser], Day(1, 8), Day(1, 10), reason);
        }
    }

    [When(@"^the user filters by ""([^""]+)""$")]
    public async Task FilterByGroup(string group)
    {
        var page = await OpenAsync("/blocked-times");
        await page.GetByLabel(driver.Text("Blocked_Filter_Group")).First.ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = group, Exact = true }).ClickAsync();
    }

    [When(@"^a user with ""([^""]+)"" but not ""([^""]+)"" opens `([^`]+)`$")]
    public async Task UserWithButNotOpens(string permission, string notHeld, string path)
    {
        Assert.NotEqual(SlotterDriver.Permission(permission), SlotterDriver.Permission(notHeld));
        await driver.CreateUserAsync("blocker", [SlotterDriver.Permission(permission)]);
        await driver.SignInAsync("blocker");
        await driver.GotoAsync(path);
    }

    [When(@"^the user selects group ""([^""]+)"" in the resource selection$")]
    public async Task SelectGroup(string group)
    {
        await ResourcesAsync();
        var page = await OpenAsync("/blocked-times/new");
        await page.GetByText(group, new() { Exact = true }).ClickAsync();
    }

    [When(@"^the user aborts$")]
    public async Task Abort() =>
        await (await driver.PageAsync()).GetByRole(AriaRole.Button, new() { Name = driver.Text("Blocked_Conflicts_Abort"), Exact = true }).ClickAsync();

    [When(@"^the user deletes a blocked time and confirms$")]
    public async Task Delete()
    {
        await ResourcesAsync();
        await driver.CreateBlockedTimeAsync([Laser], Day(1, 8), Day(1, 10), "Maintenance");
        var page = await OpenAsync("/blocked-times");
        await Row(page, "Maintenance").GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Delete") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Delete"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [When(@"^the user chooses ""copy"", sets the date to the next Monday and saves$")]
    public async Task CopyToNextMonday()
    {
        var page = await OpenAsync("/blocked-times");
        await Row(page, _reason!).GetByRole(AriaRole.Link, new() { Name = driver.Text("Common_Copy") }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/new\\?copy="));
        foreach (var field in new[] { "Blocked_StartDate", "Blocked_EndDate" })
        {
            var input = page.GetByLabel(driver.Text(field));
            await input.FillAsync(Day(7, 0).ToString("d", driver.Culture));
            await input.PressAsync("Tab");
        }

        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();
        await Expect(page.GetByText(driver.Text("Blocked_Saved"), new() { Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^only the one that starts tomorrow is listed$")]
    public Task OnlyTomorrow() => OnlyListed("Tomorrow");

    [Then(@"^only the blocked time for ""([^""]+)"" is listed$")]
    public Task OnlyFor(string resource) => OnlyListed($"Block {resource}");

    [Then(@"^only the blocked time ""([^""]+)"" is listed$")]
    public Task OnlyReason(string reason) => OnlyListed(reason);

    [Then(@"^the list shows ""([^""]+)"" for ""([^""]+)"" without a link$")]
    public async Task EventWithoutLink(string text, string resource)
    {
        var page = await driver.PageAsync();
        var name = text[(text.IndexOf(": ", StringComparison.Ordinal) + 2)..];
        var row = Row(page, name);
        await Expect(row).ToContainTextAsync($"{driver.Text("Event_Label")}: {name}");
        await Expect(row).ToContainTextAsync(resource);
        await Expect(row.GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
    }

    [Then(@"^all resources of ""([^""]+)"" are selected and can be deselected one by one$")]
    public async Task GroupSelected(string group)
    {
        var page = await driver.PageAsync();
        var select = page.GetByLabel(driver.Text("Booking_Field_Resources")).First;
        var members = Groups[group].ToList();
        await Expect(select).ToHaveValueAsync(string.Join(", ", members));
        await page.GetByTestId("resources").ClickAsync();
        while (members.Count > 0)
        {
            await page.GetByRole(AriaRole.Option, new() { Name = members[0], Exact = true }).ClickAsync();
            members.RemoveAt(0);
            await Expect(select).ToHaveValueAsync(string.Join(", ", members));
        }
    }

    [Then(@"^neither the blocked time nor the booking changes$")]
    public async Task NothingChanged()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Blocked_Conflicts_Title"))).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync(new Regex("/blocked-times/new"));
        page = await driver.GotoAsync("/blocked-times");
        await Expect(page.GetByText(driver.Text("Blocked_List_Empty"))).ToBeVisibleAsync();
        page = await driver.GotoAsync($"/bookings/{_bookingId}");
        await Expect(page.GetByText("Laser cutter").First).ToBeVisibleAsync();
        // An active booking still offers cancelling.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel") })).ToBeVisibleAsync();
    }

    [Then(@"^it is no longer listed$")]
    public async Task NoLongerListed()
    {
        var page = await driver.PageAsync();
        await Expect(Row(page, "Maintenance")).ToHaveCountAsync(0);
        await Expect(Row(await driver.GotoAsync("/blocked-times"), "Maintenance")).ToHaveCountAsync(0);
    }

    [Then(@"^its row offers neither ""end now"" nor ""delete""$")]
    public async Task NoActions()
    {
        var row = Row(await driver.PageAsync(), "Laser cutter introduction");
        await Expect(row).ToContainTextAsync(driver.Text("Blocked_Running"));
        // No action button at all, so a renamed "end now" cannot slip through; the event name may link to the event.
        await Expect(row.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
    }

    [Then(@"^a second blocked time exists on the next Monday (\d\d):(\d\d)–(\d\d):(\d\d), and the first is unchanged$")]
    public async Task CopyExists(int startHour, int startMinute, int endHour, int endMinute)
    {
        var page = await driver.GotoAsync("/blocked-times");
        var rows = Row(page, _reason!);
        await Expect(rows).ToHaveCountAsync(2);
        foreach (var days in new[] { 0, 7 })
        {
            await Expect(rows.Filter(new() { HasText = Period(Day(days, startHour, startMinute), Day(days, endHour, endMinute)) })).ToHaveCountAsync(1);
        }
    }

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

    private static ILocator Row(IPage page, string text) => page.Locator("tbody tr").Filter(new() { HasText = text });

    private async Task OnlyListed(string reason)
    {
        var page = await driver.PageAsync();
        await Expect(Row(page, reason)).ToHaveCountAsync(1);
        await Expect(page.Locator("[data-testid=blocked-times] tbody tr")).ToHaveCountAsync(1);
    }

    private async Task ResourceAsync(string name, string group)
    {
        var groupId = await driver.GroupAsync(group);
        await driver.CreateResourceAsync(name, configure: r => r.GroupId = groupId);
    }

    private async Task ResourcesAsync()
    {
        foreach (var (group, resources) in Groups)
        {
            foreach (var resource in resources)
            {
                await ResourceAsync(resource, group);
            }
        }
    }

    private async Task<IPage> OpenAsync(string path)
    {
        await driver.ActAsync();
        return await driver.GotoAsync(path);
    }

    private async Task SelectResourceAsync(IPage page, string resource)
    {
        await page.GetByTestId("resources").ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = resource, Exact = true }).ClickAsync();
        await page.Keyboard.PressAsync("Escape");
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
}
