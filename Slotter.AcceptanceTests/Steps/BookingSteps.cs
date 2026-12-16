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

    /// <summary>Access through the user's role; the other resource only for an access role without members.</summary>
    [Given(@"^""([^""]+)"" has booking access to ""([^""]+)"" but not to ""([^""]+)""$")]
    public async Task AccessToOneResource(string userName, string bookable, string notBookable)
    {
        await driver.CreateResourceAsync(bookable, accessFor: [userName]);
        await driver.CreateResourceAsync(notBookable, accessFor: []);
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
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Server.Today.Day.ToString(), Exact = true }).ClickAsync();
        var slot = page.GetByTestId("start-times").GetByRole(AriaRole.Button, new() { NameRegex = StartsWith(Time(At(start))) });
        await slot.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Book", Exact = true }).ClickAsync();
    }

    [When(@"^""[^""]+"" opens the details page of (?:that|the) booking$")]
    public async Task OpenDetails()
    {
        await driver.GotoAsync($"/bookings/{driver.LastBookingId}");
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

    /// <summary>The booking page's own message, not the generic page for unknown URLs, and nothing of the booking.</summary>
    [Then(@"^""not found"" is shown$")]
    public async Task NotFoundShown()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Booking", Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText("Booking not found.", new() { Exact = true })).ToBeVisibleAsync();
        foreach (var name in driver.ResourceNames)
        {
            await Expect(page.GetByText(name)).ToHaveCountAsync(0);
        }
    }

    private DateTime At(string time) => driver.Server.Today + TimeSpan.Parse(time);

    private string Time(DateTime at) => at.ToString("t", driver.Culture);

    /// <summary>Name starting with <paramref name="text"/> as a whole word; any whitespace matches (cultures use narrow no-break spaces).</summary>
    private static Regex StartsWith(string text) =>
        new("^" + string.Join(@"\s", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape)) + @"\b");
}
