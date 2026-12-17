using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>The booking calendar.</summary>
[Binding]
public sealed class CalendarSteps(SlotterDriver driver)
{
    /// <summary>Without resources arranged by a step, creates two and reloads, so "all resources" means something.</summary>
    [Then(@"^today's calendar with all resources is shown$")]
    public async Task TodaysCalendar()
    {
        var page = await driver.PageAsync();
        if (driver.ResourceNames.Count == 0)
        {
            await driver.CreateResourceAsync("Laser cutter");
            await driver.CreateResourceAsync("Prusa MK4");
            await driver.GotoAsync(new Uri(page.Url).PathAndQuery);
        }

        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Calendar", Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText(driver.Server.Today.ToString("D", driver.Culture), new() { Exact = true })).ToBeVisibleAsync();
        var calendar = page.GetByTestId("calendar");
        foreach (var name in driver.ResourceNames)
        {
            await Expect(calendar.GetByText(name, new() { Exact = true }).First).ToBeVisibleAsync();
        }
    }

    [Then(@"^the booking calendar is shown$")]
    public async Task CalendarShown()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/calendar"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Calendar", Exact = true })).ToBeVisibleAsync();
    }
}
