using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Resources, bookings and the booking pages. A resource no step arranged is "Prusa MK4", open Monday–Friday 12:00–18:00;
/// "Monday" is today in the app (see <see cref="SlotterServer.Today"/>).
/// </summary>
[Binding]
public sealed class BookingSteps(SlotterDriver driver)
{
    private const string DefaultResource = "Prusa MK4";

    /// <summary>Access through the user's role; the other resource only for an access role without members.</summary>
    [Given(@"^""(\w+)"" holds (""[^""]+"") and has access to ""([^""]+)"" but not to ""([^""]+)""$")]
    public async Task HoldsAndHasAccess(string userName, string permission, string bookable, string notBookable)
    {
        await driver.CreateUserAsync(userName, [SlotterDriver.Permission(Patterns.Quoted(permission).Single())]);
        await driver.CreateResourceAsync(bookable, accessFor: [userName]);
        await driver.CreateResourceAsync(notBookable, accessFor: []);
    }

    [Given(@"^a booking of ""(\w+)""$")]
    public async Task BookingOf(string userName)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.CreateResourceAsync(DefaultResource);
        await driver.BookAsync(userName, DefaultResource, At("13:00"), At("14:00"));
    }

    [When(@"^""(\w+)"" saves a valid booking$")]
    public async Task SavesValidBooking(string userName)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.CreateResourceAsync(DefaultResource);
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/book");
        await page.GetByTestId("resource-chips").GetByText(DefaultResource, new() { Exact = true }).ClickAsync();
        await page.GetByTestId("duration-chips").GetByText("1 h", new() { Exact = true }).ClickAsync();
        // MudBlazor names day buttons by the full date in the UI culture.
        await page.GetByTestId("day-picker").GetByRole(AriaRole.Button, new() { Name = driver.Server.Today.ToString("D", driver.UiCulture), Exact = true })
            .ClickAsync();
        await page.GetByTestId("start-times").GetByRole(AriaRole.Button, new() { NameRegex = Patterns.StartsWith(Time(At("13:00"))) }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Book", Exact = true }).ClickAsync();
    }

    [When(@"^""(\w+)"" opens its details page$")]
    public async Task OpensDetails(string userName)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.SignInAsync(userName);
        await driver.GotoAsync($"/bookings/{driver.LastBookingId}");
    }

    [Then(@"^""([^""]+)"" is offered and ""([^""]+)"" is not$")]
    public async Task ChipShown(string shown, string hidden)
    {
        await driver.ExpectNoAccessDeniedAsync();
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

    /// <summary>An action of the details page; the page is the booking's, not the "not found" message.</summary>
    [Then(@"^""(Edit|Cancel)"" is shown$")]
    public async Task ActionShown(string action)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex($@"/bookings/{driver.LastBookingId}$"));
        var name = driver.Text($"Booking_{action}");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true })
            .Or(page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }))).ToBeVisibleAsync();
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
}
