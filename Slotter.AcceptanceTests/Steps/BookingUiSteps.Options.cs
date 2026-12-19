using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Options asked after the resource: "Sewing machine" (slot length 1 hour) with the option "Booking type" (required, so the preselected
/// interval waits for the value): "On site" without and "Lending" with
/// booking rules (slot length 1 day, end in a later opening window, unless a step says otherwise).
/// </summary>
public sealed partial class BookingUiSteps
{
    private const string Sewing = "Sewing machine";
    private const string BookingType = "Booking type";

    private async Task<int> BookingTypeAsync(EndRule? endRule = EndRule.EndInLaterOpening) =>
        await driver.OptionAsync(BookingType,
            new ResourceOptionValue { Name = "On site", PriceMode = PriceMode.Adds },
            new ResourceOptionValue { Name = "Lending", PriceMode = PriceMode.Adds, SlotMinutes = 1440, EndRule = endRule });

    private async Task<int> SewingAsync(string name = Sewing, string? group = null, bool withOption = true, EndRule? endRule = EndRule.EndInLaterOpening)
    {
        var option = withOption ? await BookingTypeAsync(endRule) : 0;
        var groupId = group is null ? (int?)null : await driver.GroupAsync(group);
        return await driver.CreateResourceAsync(name, configure: r =>
        {
            r.SlotMinutes = 60;
            r.GroupId = groupId;
            r.Options = withOption ? [new ResourceOptionAssignment { OptionId = option, Required = true }] : [];
        });
    }

    private async Task<IPage> OpenBookAsAsync(string userName)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.SignInAsync(userName);
        return await driver.GotoAsync("/book");
    }

    private async Task SelectValueAsync(IPage page, string value)
    {
        await OpenSelectAsync(page, BookingType);
        await page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^" + Regex.Escape(value)) }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Option)).ToHaveCountAsync(0);
    }

    [Given(@"^""([^""]+)"" with the option ""Booking type"" with the values ""On site"" and ""Lending""$")]
    public async Task SewingWithBookingType(string resource) => await SewingAsync(resource);

    [Given(@"^the same resource with slot length 1 hour and ""Lending"" with slot length 1 day$")]
    public async Task SameSewing() => await SewingAsync(endRule: null);

    [Given(@"^the same resource, ""Lab"" open Monday to Friday 12:00–18:00 and ""Lending"" with end rule ""end in a later opening window""$")]
    public async Task SameSewingLending() => await SewingAsync();

    [Given(@"^""([^""]+)"" with ""Lending"" with slot length 1 day$")]
    public async Task SewingWithLending(string resource) => await SewingAsync(resource, endRule: null);

    /// <summary>Six other resources first, so that the sewing machine gets id 7 as the link in the spec expects.</summary>
    [Given(@"^""([^""]+)"" is free Monday (\d\d:\d\d) to Tuesday (\d\d:\d\d) for ""(\w+)""$")]
    public async Task FreeTwoDays(string resource, string start, string end, string userName)
    {
        for (var i = 1; i <= 6; i++)
        {
            await driver.CreateResourceAsync($"Resource {i}");
        }

        Assert.Equal(7, await SewingAsync(resource));
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
    }

    [Given(@"^""([^""]+)"" and ""([^""]+)"" in ""([^""]+)"" both have ""Booking type""$")]
    public async Task GroupBothHaveOption(string first, string second, string group)
    {
        await SewingAsync(first, group);
        await SewingAsync(second, group);
    }

    [Given(@"^""([^""]+)"" has ""Booking type"" and ""([^""]+)"" has no option$")]
    public async Task GroupMixedOptions(string first, string second)
    {
        await SewingAsync(first, "Sewing");
        await SewingAsync(second, "Sewing", withOption: false);
    }

    [When(@"^""(\w+)"" selects ""([^""]+)"" on `/book`$")]
    public async Task UserSelectsOnBookPage(string userName, string resource) => await SelectChipAsync(await OpenBookAsAsync(userName), resource);

    [When(@"^""(\w+)"" selects ""([^""]+)"" and ""([^""]+)""$")]
    public async Task UserSelectsResourceAndValue(string userName, string resource, string value)
    {
        var page = await OpenBookAsAsync(userName);
        await SelectChipAsync(page, resource);
        await SelectValueAsync(page, value);
    }

    [When(@"^""(\w+)"" selects ""([^""]+)"", ""([^""]+)"", 1 day and Monday$")]
    public async Task UserSelectsValueDayAndMonday(string userName, string resource, string value)
    {
        await UserSelectsResourceAndValue(userName, resource, value);
        var page = await driver.PageAsync();
        await page.GetByTestId("duration-chips").GetByText(driver.Text("Book_Days", 1), new() { Exact = true }).ClickAsync();
        await DayAsync(page, At("00:00"));
    }

    [When(@"^""(\w+)"" selects the value ""([^""]+)""$")]
    public async Task UserSelectsValue(string userName, string value) => await SelectValueAsync(await driver.PageAsync(), value);

    [When(@"^""(\w+)"" selects ""any"" of ""([^""]+)""$")]
    public async Task UserSelectsAny(string userName, string group) => await SelectAnyAsync(await OpenBookAsAsync(userName), group);

    [Then(@"^the page asks for ""([^""]+)"" before the duration$")]
    public async Task AsksBeforeDuration(string option)
    {
        var page = await driver.PageAsync();
        var step = page.GetByTestId("booking-options-step");
        await Expect(step.Locator(".mud-select").Filter(new() { HasText = option }).First).ToBeVisibleAsync();
        await SelectValueAsync(page, "On site");
        var duration = page.GetByLabel(driver.Text("Book_DurationHours"));
        await Expect(duration).ToBeVisibleAsync();
        // Only the order is part of the scenario; that the duration waits for a required option is arranged, not checked.
        Assert.True((await step.BoundingBoxAsync())!.Y < (await duration.BoundingBoxAsync())!.Y, "The options are not asked before the duration.");
    }

    [Then(@"^the page asks for the duration without asking for ""([^""]+)""$")]
    public async Task AsksDurationOnly(string option)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByLabel(driver.Text("Book_DurationHours"))).ToBeVisibleAsync();
        await Expect(page.GetByTestId("booking-options-step")).ToHaveCountAsync(0);
        await Expect(page.Locator(".mud-select").Filter(new() { HasText = option })).ToHaveCountAsync(0);
    }

    /// <summary>1.5 days hides the day step and shows the error; 2 days shows the day step again.</summary>
    [Then(@"^only durations of whole days are accepted$")]
    public async Task OnlyWholeDays()
    {
        var page = await driver.PageAsync();
        var field = page.GetByLabel(driver.Text("Book_DurationDays"));
        await DaysFieldAsync(page, "1.5");
        await Expect(page.GetByTestId("day-picker")).ToHaveCountAsync(0);
        await Expect(SlotterDriver.FieldError(page, field)).ToBeVisibleAsync();
        await DaysFieldAsync(page, "2");
        await Expect(page.GetByTestId("day-picker")).ToBeVisibleAsync();
        await Expect(SlotterDriver.FieldError(page, field)).ToHaveCountAsync(0);
    }

    [Then(@"^the page asks for the duration in days$")]
    public async Task AsksInDays()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByLabel(driver.Text("Book_DurationDays"))).ToHaveValueAsync("1");
        await Expect(page.GetByTestId("duration-chips").Locator(".mud-chip"))
            .ToHaveTextAsync([.. new[] { 1, 2, 3, 7 }.Select(d => driver.Text("Book_Days", d))]);
    }

    [Then(@"^the details step for ""([^""]+)"", Monday (\d\d:\d\d) to Tuesday (\d\d:\d\d) is shown$")]
    public async Task DetailsStepTwoDays(string resource, string start, string end)
    {
        var page = await driver.PageAsync();
        await Expect(Chip(page, resource)).ToHaveClassAsync(new Regex("mud-chip-selected"));
        await Expect(page.GetByText(driver.Text("Book_Details"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText(driver.Period(At(start), At(end, 1)), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByTestId("chosen-value")).ToContainTextAsync("Lending");
    }

    private async Task DaysFieldAsync(IPage page, string days)
    {
        var field = page.GetByLabel(driver.Text("Book_DurationDays"));
        await field.ClickAsync();
        await field.PressAsync("Control+A");
        await field.PressSequentiallyAsync(days);
        await field.PressAsync("Tab");
    }
}
