using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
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
[Scope(Feature = "block-management-ui")]
public sealed class BlockedTimeSteps(SlotterDriver driver)
{
    private const string Laser = "Laser cutter";
    private int? _bookingId;
    private int? _blockId;
    private string? _reason;

    /// <summary>Resources per group, as <see cref="ResourcesAsync"/> arranges them.</summary>
    private static readonly Dictionary<string, string[]> Groups = new()
    {
        ["3D printing"] = ["Prusa MK4", "Ultimaker"],
        ["Laser"] = [Laser],
    };

    [Given(@"^a block that ended yesterday and one that starts tomorrow$")]
    public async Task EndedAndUpcoming()
    {
        await ResourcesAsync();
        await driver.CreateBlockedTimeAsync([Laser], driver.Day(-1, 8), driver.Day(-1, 10), "Yesterday");
        await driver.CreateBlockedTimeAsync([Laser], driver.Day(1, 8), driver.Day(1, 10), "Tomorrow");
    }

    [Given(@"^blocks for ""([^""]+)"" \(group ""([^""]+)""\) and ""([^""]+)"" \(group ""([^""]+)""\)$")]
    public async Task BlockedTimesForGroups(string first, string firstGroup, string second, string secondGroup)
    {
        await ResourceAsync(first, firstGroup);
        await ResourceAsync(second, secondGroup);
        await driver.CreateBlockedTimeAsync([first], driver.Day(1, 8), driver.Day(1, 10), $"Block {first}");
        await driver.CreateBlockedTimeAsync([second], driver.Day(1, 8), driver.Day(1, 10), $"Block {second}");
    }

    [Given(@"^the event ""([^""]+)"" occupies ""([^""]+)"" tomorrow$")]
    public async Task EventTomorrow(string name, string resource)
    {
        await ResourcesAsync();
        await driver.CreateEventAsync(name, resource, driver.Day(1, 8), driver.Day(1, 10));
    }

    /// <summary>Today 08:00–12:00 on "Laser cutter"; the clock stands at 09:00.</summary>
    [Given(@"^the event ""([^""]+)"" is running$")]
    public async Task EventRunning(string name)
    {
        await ResourcesAsync();
        await driver.CreateEventAsync(name, Laser, driver.Day(0, 8), driver.Day(0, 12));
    }

    /// <summary>A booking of "jdoe" for "Laser cutter" Wednesday 13:00–14:00 and a block over it.</summary>
    [Given(@"^the booking of ""(\w+)"" Wednesday (\d\d):(\d\d)–(\d\d):(\d\d) conflicts with a block for ""([^""]+)""$")]
    public async Task BookingConflicts(string userName, int startHour, int startMinute, int endHour, int endMinute, string resource)
    {
        await ResourcesAsync();
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync(userName, resource, driver.Day(2, startHour, startMinute), driver.Day(2, endHour, endMinute));
        _blockId = await driver.CreateBlockedTimeAsync([resource], driver.Day(0, 8), driver.Day(4, 18), "Out of order");
    }

    [Given(@"^the page of a block lists the booking of ""(\w+)""$")]
    public async Task PageListsBooking(string userName)
    {
        await BookingConflicts(userName, 13, 0, 14, 0, Laser);
        var page = await OpenAsync($"/blocks/{_blockId}");
        await Expect(SlotterDriver.Conflicts(page).Locator("tbody tr")).ToContainTextAsync(userName);
    }

    [Given(@"^no booking conflicts with a block$")]
    public async Task NoConflicts()
    {
        await ResourcesAsync();
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.BookAsync("jdoe", Laser, driver.Day(2, 13), driver.Day(2, 14));
        _blockId = await driver.CreateBlockedTimeAsync([Laser], driver.Day(1, 8), driver.Day(1, 18), "Out of order");
    }

    [Given(@"^""(\w+)"" has booked ""([^""]+)"" Wednesday (\d\d):(\d\d)–(\d\d):(\d\d)$")]
    public async Task HasBooked(string userName, string resource, int startHour, int startMinute, int endHour, int endMinute)
    {
        await ResourcesAsync();
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync(userName, resource, driver.Day(2, startHour, startMinute), driver.Day(2, endHour, endMinute));
    }

    [When(@"^an authorized user opens the page of that block$")]
    public async Task AuthorizedOpensBlock()
    {
        await driver.EnsureUserAsync("authorized", [.. Permissions.All]);
        await OpenAsync($"/blocks/{_blockId}");
    }

    [When(@"^an authorized user saves a block for ""([^""]+)"" Monday–Friday$")]
    public async Task SavesWeek(string resource)
    {
        await driver.EnsureUserAsync("authorized", [.. Permissions.All]);
        var page = await OpenAsync("/blocks/new");
        await SelectResourceAsync(page, resource);
        await driver.SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", driver.Day(0, 8));
        await page.GetByLabel(driver.Text("Blocked_OpenEnd")).UncheckAsync();
        await driver.SetDateTimeAsync(page, "Blocked_EndDate", "Blocked_EndTime", driver.Day(4, 18));
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Blocked_Field_Reason")), "Out of order");
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();
    }

    [Given(@"^the set ""([^""]+)"" with the members ""([^""]+)"" and ""([^""]+)""$")]
    public async Task SetWithMembers(string set, string first, string second) => await driver.CreateSetAsync(set, [first, second]);

    [Given(@"^the set ""([^""]+)"" with (\d+) members$")]
    public async Task SetWithCount(string set, int members) => await driver.CreateResourceAsync(set, configure: r => r.Instances = members);

    [Given(@"^""([^""]+)"" with 1 instance$")]
    public async Task SingleResource(string resource) => await driver.CreateResourceAsync(resource);

    [When(@"^the user opens `/blocks/new`, selects ""([^""]+)"" with the selected member ""([^""]+)"", enters the reason ""([^""]+)"" and saves$")]
    public async Task BlocksMember(string set, string member, string reason)
    {
        var page = await OpenAsync("/blocks/new");
        await SelectResourceAsync(page, set);
        var choice = await ChooseAsync(page, set, "Blocked_Members_Selected");
        await choice.GetByTestId("member-select").ClickAsync();
        var option = page.GetByRole(AriaRole.Option, new() { Name = member, Exact = true });
        await option.ClickAsync();
        await Expect(option).ToHaveAttributeAsync("aria-selected", "true");
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator(".mud-popover-open")).ToHaveCountAsync(0);
        await SaveAsync(page, reason);
    }

    [When(@"^the user opens `/blocks/new`, selects ""([^""]+)"" with (\d+) members, enters the reason ""([^""]+)"" and saves$")]
    public async Task BlocksNumber(string set, int members, string reason)
    {
        var page = await OpenAsync("/blocks/new");
        await SelectResourceAsync(page, set);
        var choice = await ChooseAsync(page, set, "Blocked_Members_Number");
        await SlotterDriver.FillAsync(choice.GetByLabel(driver.Text("Blocked_Field_MemberCount"), new() { Exact = true }), members.ToString());
        await SaveAsync(page, reason);
    }

    [When(@"^the user opens `/blocks/new` and selects ""([^""]+)""$")]
    public async Task OpensAndSelects(string resource) => await SelectResourceAsync(await OpenAsync("/blocks/new"), resource);

    [Then(@"^no choice of instances is shown$")]
    public async Task NoChoice() => await Expect((await driver.PageAsync()).GetByTestId("members-choice")).ToHaveCountAsync(0);

    [Then(@"^a block of (\d+) instances of ""([^""]+)"" exists$")]
    public async Task BlockOfNumber(int instances, string set)
    {
        await using var db = await driver.DbAsync();
        var row = Assert.Single(await db.BlockedTimeResources.Include(r => r.Resource).ToListAsync());
        Assert.Equal((set, (int?)instances), (row.Resource!.Name, row.Instances));
    }

    [Then(@"^a block of ""([^""]+)"" exists and ""([^""]+)"" is not part of it$")]
    public async Task BlockOfMemberOnly(string member, string set)
    {
        await using var db = await driver.DbAsync();
        var block = await db.BlockedTimes.Include(b => b.Resources).ThenInclude(r => r.Resource).SingleAsync();
        Assert.Equal([member], block.Resources.Select(r => r.Resource!.Name));
        Assert.DoesNotContain(set, block.Resources.Select(r => r.Resource!.Name));
    }

    [When(@"^the user chooses ""Cancel booking"" and confirms$")]
    public async Task CancelsBooking()
    {
        var page = await driver.PageAsync();
        await SlotterDriver.Conflicts(page).GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel"), Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [Then(@"^the page lists the booking of ""(\w+)"" for ""([^""]+)"" Wednesday (\d\d):(\d\d)–(\d\d):(\d\d)$")]
    public async Task PageLists(string userName, string resource, int startHour, int startMinute, int endHour, int endMinute)
    {
        var rows = SlotterDriver.Conflicts(await driver.PageAsync()).Locator("tbody tr");
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows).ToContainTextAsync(userName);
        await Expect(rows).ToContainTextAsync(resource);
        await Expect(rows).ToContainTextAsync(driver.Period(driver.Day(2, startHour, startMinute), driver.Day(2, endHour, endMinute)));
    }

    [Then(@"^the booking of ""(\w+)"" is cancelled and no longer listed$")]
    public async Task CancelledAndGone(string userName)
    {
        var page = await driver.PageAsync();
        await Expect(SlotterDriver.StatusMessages(page)).ToContainTextAsync(driver.Text("Booking_Cancelled"));
        await Expect(SlotterDriver.Conflicts(page)).ToHaveCountAsync(0);
        page = await driver.GotoAsync($"/bookings/{_bookingId}");
        await Expect(page.GetByText(userName).First).ToBeVisibleAsync();
        // A cancelled booking no longer offers cancelling.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel") })).ToHaveCountAsync(0);
    }

    [Then(@"^no list of conflicting bookings is shown$")]
    public async Task NoList()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByLabel(driver.Text("Blocked_Field_Reason"))).ToHaveValueAsync("Out of order");
        await Expect(SlotterDriver.Conflicts(page)).ToHaveCountAsync(0);
    }

    [Then(@"^the page of the block is shown with ""([^""]+)"" and lists the booking of ""(\w+)""$")]
    public async Task BlockPageShown(string message, string userName)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/blocks/\\d+$"));
        await Expect(SlotterDriver.StatusMessages(page)).ToContainTextAsync(driver.Text("Blocked_SavedConflict"));
        Assert.Equal(message, SlotterDriver.TextIn("en", "Blocked_SavedConflict"));
        var rows = SlotterDriver.Conflicts(page).Locator("tbody tr");
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows).ToContainTextAsync(userName);
    }

    [Given(@"^a block ""([^""]+)"" for ""([^""]+)"" on Monday (\d\d):(\d\d)–(\d\d):(\d\d)$")]
    public async Task BlockedTimeOnMonday(string reason, string resource, int startHour, int startMinute, int endHour, int endMinute)
    {
        await ResourcesAsync();
        _reason = reason;
        await driver.CreateBlockedTimeAsync([resource], driver.Day(0, startHour, startMinute), driver.Day(0, endHour, endMinute), reason);
    }

    [Given(@"^blocks with reasons ((?:""[^""]+""(?:, | and )?)+)$")]
    public async Task BlockedTimesWithReasons(string reasons)
    {
        await ResourcesAsync();
        foreach (var reason in Patterns.Quoted(reasons))
        {
            await driver.CreateBlockedTimeAsync([Laser], driver.Day(1, 8), driver.Day(1, 10), reason);
        }
    }

    [When(@"^the user filters by ""([^""]+)""$")]
    public async Task FilterByGroup(string group)
    {
        var page = await OpenAsync("/blocks");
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
        var page = await OpenAsync("/blocks/new");
        await page.GetByText(group, new() { Exact = true }).ClickAsync();
    }

    [When(@"^the user deletes a block and confirms$")]
    public async Task Delete()
    {
        await ResourcesAsync();
        await driver.CreateBlockedTimeAsync([Laser], driver.Day(1, 8), driver.Day(1, 10), "Maintenance");
        var page = await OpenAsync("/blocks");
        await Row(page, "Maintenance").GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Delete") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Delete"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [When(@"^the user chooses ""copy"", sets the date to the next Monday and saves$")]
    public async Task CopyToNextMonday()
    {
        var page = await OpenAsync("/blocks");
        await Row(page, _reason!).GetByRole(AriaRole.Link, new() { Name = driver.Text("Common_Copy") }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/new\\?copy="));
        await driver.SetDateAsync(page, "Blocked_StartDate", driver.Day(7, 0));
        await driver.SetDateAsync(page, "Blocked_EndDate", driver.Day(7, 0));

        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();
        await Expect(page.GetByText(driver.Text("Blocked_Saved"), new() { Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^only the one that starts tomorrow is listed$")]
    public Task OnlyTomorrow() => OnlyListed("Tomorrow");

    [Then(@"^only the block for ""([^""]+)"" is listed$")]
    public Task OnlyFor(string resource) => OnlyListed($"Block {resource}");

    [Then(@"^only the block ""([^""]+)"" is listed$")]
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

    [Then(@"^it is no longer listed$")]
    public async Task NoLongerListed()
    {
        var page = await driver.PageAsync();
        await Expect(Row(page, "Maintenance")).ToHaveCountAsync(0);
        await Expect(Row(await driver.GotoAsync("/blocks"), "Maintenance")).ToHaveCountAsync(0);
    }

    [Then(@"^its row offers neither ""end now"" nor ""delete""$")]
    public async Task NoActions()
    {
        var row = Row(await driver.PageAsync(), "Laser cutter introduction");
        await Expect(row).ToContainTextAsync(driver.Text("Blocked_Running"));
        // No action button at all, so a renamed "end now" cannot slip through; the event name may link to the event.
        await Expect(row.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
    }

    [Then(@"^a second block exists on the next Monday (\d\d):(\d\d)–(\d\d):(\d\d), and the first is unchanged$")]
    public async Task CopyExists(int startHour, int startMinute, int endHour, int endMinute)
    {
        var page = await driver.GotoAsync("/blocks");
        var rows = Row(page, _reason!);
        await Expect(rows).ToHaveCountAsync(2);
        foreach (var days in new[] { 0, 7 })
        {
            await Expect(rows.Filter(new() { HasText = driver.Period(driver.Day(days, startHour, startMinute), driver.Day(days, endHour, endMinute)) })).ToHaveCountAsync(1);
        }
    }



    private static ILocator Row(IPage page, string text) => page.Locator("tbody tr").Filter(new() { HasText = text });

    private async Task OnlyListed(string reason)
    {
        var page = await driver.PageAsync();
        await Expect(Row(page, reason)).ToHaveCountAsync(1);
        await Expect(page.Locator("[data-testid=blocks] tbody tr")).ToHaveCountAsync(1);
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

    /// <summary>Picks the option <paramref name="key"/> in the choice of members of <paramref name="set"/>; returns the choice.</summary>
    private async Task<ILocator> ChooseAsync(IPage page, string set, string key)
    {
        var choice = page.Locator($"[data-testid='members-choice'][data-set='{set}']");
        await choice.GetByTestId("member-mode").ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = driver.Text(key), Exact = true }).ClickAsync();
        await Expect(page.Locator(".mud-popover-open")).ToHaveCountAsync(0);
        return choice;
    }

    private async Task SaveAsync(IPage page, string reason)
    {
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Blocked_Field_Reason")), reason);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();
        await Expect(page.GetByText(driver.Text("Blocked_Saved"), new() { Exact = true })).ToBeVisibleAsync();
    }

    private async Task SelectResourceAsync(IPage page, string resource)
    {
        await page.GetByTestId("resources").ClickAsync();
        var option = page.GetByRole(AriaRole.Option, new() { Name = resource, Exact = true });
        await option.ClickAsync();
        // Close the list only after the server rendered the choice; an Escape during that render can be lost and leave the list over
        // the next field.
        await Expect(option).ToHaveAttributeAsync("aria-selected", "true");
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator(".mud-popover-open")).ToHaveCountAsync(0);
    }

}
