using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Calendar;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Calendar subscription page in the browser; the subscription link is read from the page's link field.</summary>
[Binding]
[Scope(Feature = "calendar-feed-ui")]
public sealed class CalendarFeedUiSteps(SlotterDriver driver)
{
    private string? _shownBefore;

    private static ILocator LinkField(IPage page) => page.Locator("#calendar-link");

    private async Task<IPage> PageAsync() => await driver.PageAsync();

    private async Task ClickAsync(string key) =>
        await (await PageAsync()).GetByRole(AriaRole.Button, new() { Name = driver.Text(key), Exact = true }).Or(
            (await PageAsync()).GetByRole(AriaRole.Link, new() { Name = driver.Text(key), Exact = true })).First.ClickAsync();

    [Given(@"^""(\w+)"" has no subscription link$")]
    public async Task NoLink(string userName) => await driver.EnsureUserAsync(userName, Permissions.BookResources);

    [Given(@"^""(\w+)"" has a subscription link$")]
    public async Task HasLink(string userName)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        using var scope = driver.Server.Services.CreateScope();
        Assert.NotNull(await scope.ServiceProvider.GetRequiredService<CalendarFeedService>().CreateAsync(driver.User(userName).Id));
    }

    [When(@"^""(\w+)"" selects ""Create link""$")]
    public async Task SelectsCreate(string userName) => await ClickAsync("CalendarSubscription_Create");

    [When(@"^""(\w+)"" resets the subscription link$")]
    public async Task Resets(string userName)
    {
        var page = await PageAsync();
        _shownBefore = await LinkField(page).InputValueAsync();
        await ClickAsync("CalendarSubscription_Reset");
        await Expect(page.GetByText(driver.Text("CalendarSubscription_ResetConfirm"))).ToBeVisibleAsync();
        await ClickAsync("CalendarSubscription_Reset");
    }

    [When(@"^""(\w+)"" turns off the subscription link$")]
    public async Task TurnsOff(string userName)
    {
        var page = await PageAsync();
        await ClickAsync("CalendarSubscription_TurnOff");
        await Expect(page.GetByText(driver.Text("CalendarSubscription_TurnOffConfirm"))).ToBeVisibleAsync();
        await ClickAsync("CalendarSubscription_TurnOff");
    }

    [Then(@"^the page shows the subscription link of ""(\w+)""$")]
    public async Task ShowsLink(string userName)
    {
        var page = await PageAsync();
        await Expect(LinkField(page)).ToBeVisibleAsync();
        await using var db = await driver.DbAsync();
        var token = await db.Users.AsNoTracking().Where(u => u.UserName == userName).Select(u => u.CalendarFeedToken).SingleAsync();
        Assert.NotNull(token);
        await Expect(LinkField(page)).ToHaveValueAsync($"https://slotter.example.org/calendar/{token}.ics");
    }

    [Then(@"^the page shows a different subscription link$")]
    public async Task ShowsDifferentLink()
    {
        var page = await PageAsync();
        await Expect(page.GetByText(driver.Text("CalendarSubscription_ResetDone"))).ToBeVisibleAsync();
        await Expect(LinkField(page)).ToHaveValueAsync(new System.Text.RegularExpressions.Regex(@"^https://slotter\.example\.org/calendar/[A-Za-z0-9_-]{43}\.ics$"));
        await Expect(LinkField(page)).Not.ToHaveValueAsync(_shownBefore!);
    }

    [Then(@"^the page offers ""Create link""$")]
    public async Task OffersCreate()
    {
        var page = await PageAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("CalendarSubscription_Create"), Exact = true })).ToBeVisibleAsync();
        await Expect(LinkField(page)).ToHaveCountAsync(0);
    }

    [Then(@"^the profile navigation has no entry ""Calendar subscription""$")]
    public async Task NoProfileEntry()
    {
        var page = await PageAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = driver.Text("ManageNav_PersonalData"), Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = driver.Text("ManageNav_CalendarSubscription"), Exact = true })).ToHaveCountAsync(0);
    }
}
