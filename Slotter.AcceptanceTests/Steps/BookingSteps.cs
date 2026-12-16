using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Resources, bookings and the booking pages. "Monday" is today in the app (see <see cref="SlotterServer.Today"/>).</summary>
[Binding]
public sealed class BookingSteps(SlotterDriver driver)
{
    [Given(@"^the resources? (.+)$")]
    public async Task Resources(string names)
    {
        foreach (var name in AccountSteps.Quoted(names))
        {
            await driver.CreateResourceAsync(name);
        }
    }

    [Given(@"^""[^""]+"" has booking access to ""([^""]+)"" but not to ""([^""]+)""$")]
    public async Task AccessToOneResource(string bookable, string notBookable)
    {
        await driver.CreateResourceAsync(bookable);
        await driver.CreateResourceAsync(notBookable, bookableByAll: false);
    }

    [Given(@"^a booking of ""([^""]+)"" for ""([^""]+)"" on Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task Booking(string userName, string resource, string start, string end) =>
        driver.BookAsync(userName, resource, At(start), At(end));

    [When(@"^""[^""]+"" books ""([^""]+)"" for (\d+) hours? on Monday at (\d\d:\d\d)$")]
    public async Task BookInUi(string resource, int hours, string start)
    {
        var page = await driver.GotoAsync("/book");
        await page.GetByTestId("resource-chips").GetByText(resource, new() { Exact = true }).ClickAsync();
        await page.GetByTestId("duration-chips").GetByText($"{hours} h", new() { Exact = true }).ClickAsync();
        await page.Locator("button.mud-picker-calendar-day:not(.mud-hidden)")
            .GetByText(driver.Server.Today.Day.ToString(), new() { Exact = true }).ClickAsync();
        var from = At(start);
        var slot = page.GetByTestId("start-times").GetByRole(AriaRole.Button, new() { Name = Time(from), Exact = false });
        await slot.First.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Book", Exact = true }).ClickAsync();
    }

    [When(@"^""[^""]+"" opens the details page of (?:that|the) booking$")]
    public async Task OpenDetails()
    {
        var page = await driver.GotoAsync($"/bookings/{driver.LastBookingId}");
    }

    [Then(@"^""([^""]+)"" is shown as chip and ""([^""]+)"" is not$")]
    public async Task ChipShown(string shown, string hidden)
    {
        var chips = (await driver.PageAsync()).GetByTestId("resource-chips");
        await Expect(chips.GetByText(shown, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(chips.GetByText(hidden, new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Then(@"^the details page of the new booking is shown with ""([^""]+)""$")]
    public async Task DetailsShownWith(string message)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/bookings/\d+$"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Booking", Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText(message)).ToBeVisibleAsync();
    }

    [Then(@"^""not found"" is shown$")]
    public async Task NotFoundShown() =>
        await Expect((await driver.PageAsync()).GetByText(new Regex("not found", RegexOptions.IgnoreCase)).First).ToBeVisibleAsync();

    private DateTime At(string time) => driver.Server.Today + TimeSpan.Parse(time);

    private string Time(DateTime at) => at.ToString("t", driver.Culture);
}
