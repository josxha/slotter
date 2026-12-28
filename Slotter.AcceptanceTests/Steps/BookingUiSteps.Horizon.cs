using Microsoft.Playwright;
using Reqnroll;
using Slotter.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Booking horizon on the booking page.</summary>
public sealed partial class BookingUiSteps
{
    /// <summary>Day offset of the start time the details step of a warning scenario uses.</summary>
    private int _warningDay;

    [Given(@"^""([^""]+)"" with booking horizon (\d+) minutes and it is Monday (\d\d:\d\d)$")]
    public async Task WithHorizon(string resource, int minutes, string time)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.BookingHorizonMinutes = minutes);
        _resource = resource;
        driver.Server.SetLocal(At(time));
        // "jdoe" is the booking user of the horizon scenarios that do not arrange one.
        await driver.EnsureUserAsync("jdoe", Permissions.BookResources);
    }

    [Given(@"^""([^""]+)"" with slot length (\d+) and booking horizon (\d+) minutes and it is Monday (\d\d:\d\d)$")]
    public async Task WithSlotAndHorizon(string resource, int slot, int minutes, string time)
    {
        await driver.CreateResourceAsync(resource, configure: r => (r.SlotMinutes, r.BookingHorizonMinutes) = (slot, minutes));
        _resource = resource;
        driver.Server.SetLocal(At(time));
        await driver.EnsureUserAsync("jdoe", Permissions.BookResources);
    }

    [Given(@"^""([^""]+)"" with booking horizon (\d+) minutes and it is Monday (\d\d:\d\d); ""(\w+)"" holds ""Book resources"" and ""Ignore booking horizon""$")]
    public async Task WithHorizonAndOverride(string resource, int minutes, string time, string userName)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.BookingHorizonMinutes = minutes);
        _resource = resource;
        driver.Server.SetLocal(At(time));
        await driver.EnsureUserAsync(userName, Permissions.BookResources, Permissions.IgnoreBookingHorizon);
    }

    [When(@"^""(\w+)"" selects ""([^""]+)"", 1 hour and (\w+) next week on `/book`$")]
    public async Task SelectsNextWeek(string userName, string resource, string day)
    {
        _warningDay = Service.ServiceSteps.Offset(day) + 7;
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/book");
        await SelectChipAsync(page, resource);
        await DurationAsync(page, 1);
        await DayAsync(page, At("00:00", _warningDay));
    }

    [Then(@"^the page says that bookings can start at most (\d+) days ahead$")]
    public async Task HorizonNote(int days)
    {
        var note = (await driver.PageAsync()).GetByTestId("horizon-note");
        await Expect(note).ToBeVisibleAsync();
        await Expect(note).ToContainTextAsync(driver.Text("Duration_Days_Other", days));
    }

    [Then(@"^the latest start time offered is (\d\d:\d\d)$")]
    public async Task LatestStart(string time)
    {
        var page = await driver.PageAsync();
        await Expect(StartButtons(page).Last).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(Time(At(time, _warningDay))) + "–"));
    }
}
