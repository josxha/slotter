using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>The period filter of both event lists.</summary>
[Binding]
[Scope(Feature = "event-management-ui")]
[Scope(Feature = "event-registration-ui")]
public sealed class EventFilterSteps(SlotterDriver driver)
{
    [Then(@"^the filter ""from"" shows today and the filter ""to"" is empty$")]
    public async Task DefaultPeriod()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("filter-from")).ToHaveValueAsync(driver.Day(0, 0).ToString("d", driver.Culture));
        await Expect(page.GetByTestId("filter-to")).ToHaveValueAsync("");
    }
}
