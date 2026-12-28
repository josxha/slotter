using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Configuration;
using Slotter.Events;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Bookings list, details page and history.</summary>
public sealed partial class BookingUiSteps
{
    /// <summary>The resource opens every day 08:00–20:00, so the booking yesterday (Sunday) is possible.</summary>
    [Given(@"^""(\w+)"" has bookings on Monday and Wednesday and one that ended yesterday$")]
    public async Task BookingsMondayWednesdayYesterday(string userName)
    {
        var schedule = new OpeningHoursSchedule { Name = "Every day" };
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 8 * 60, EndMinute = 20 * 60 });
        }

        var scheduleId = await driver.CreateScheduleAsync(schedule);
        await driver.CreateResourceAsync(Prusa, configure: r => r.DefaultScheduleId = scheduleId);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await driver.BookAsync(userName, Prusa, At("13:00", 2), At("14:00", 2));
        await driver.BookAsync(userName, Prusa, At("13:00"), At("14:00"));
        await driver.BookAsync(userName, Prusa, At("13:00", -1), At("14:00", -1));
    }

    [Then(@"^the Monday and Wednesday bookings are listed in this order$")]
    public async Task MondayWednesdayListed()
    {
        var rows = MyRows(await driver.PageAsync());
        await Expect(rows).ToHaveCountAsync(2);
        await Expect(rows.Nth(0)).ToContainTextAsync(driver.ShortPeriod(At("13:00"), At("14:00")));
        await Expect(rows.Nth(1)).ToContainTextAsync(driver.ShortPeriod(At("13:00", 2), At("14:00", 2)));
    }

    /// <summary>The bookings are arranged when the page opens (see <see cref="BookingsMadeForOthersHook"/>).</summary>
    [Then(@"^only the bookings for ""(\w+)"" are listed and there is no view ""All bookings""$")]
    public async Task OnlyOwnListed(string userName)
    {
        var page = await driver.PageAsync();
        await Expect(MyRows(page)).ToHaveCountAsync(1);
        await Expect(MyRows(page)).ToContainTextAsync(Prusa);
        await Expect(MyRows(page)).ToContainTextAsync(driver.ShortPeriod(At("13:00"), At("14:00")));
        await Expect(page.GetByRole(AriaRole.Tab, new() { Name = driver.Text("MyBookings_All") })).ToHaveCountAsync(0);
    }

    /// <summary>On Wednesday, so the default cancellation deadline has not passed.</summary>
    [Given(@"^""(\w+)"" opens the details of an own booking within the cancellation deadline$")]
    public async Task OpensOwnBooking(string userName)
    {
        await driver.CreateResourceAsync(Prusa);
        await driver.CreateUserAsync(userName, [Permissions.BookResources]);
        _bookingId = await driver.BookAsync(userName, Prusa, At("13:00", 2), At("14:00", 2));
        await driver.SignInAsync(userName);
        await driver.GotoAsync($"/bookings/{_bookingId}");
    }

    [Then(@"^""Cancel"" is shown and ""Edit"" is not$")]
    public async Task CancelNotEdit()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel") })).ToBeVisibleAsync();
        await Expect(page.GetByText(driver.Text("Booking_Edit"), new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Given(@"^""(\w+)"" holds ""([^""]+)""; bookings exist for ""([^""]+)"" and ""([^""]+)""$")]
    public async Task ViewerAndBookings(string viewer, string permission, string first, string second)
    {
        await driver.CreateUserAsync(viewer, [SlotterDriver.Permission(permission)], act: false);
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.CreateResourceAsync(first);
        await driver.CreateResourceAsync(second);
        await driver.BookAsync("jdoe", first, At("13:00"), At("14:00"));
        await driver.BookAsync("jdoe", second, At("13:00"), At("14:00"));
    }

    [When(@"^""(\w+)"" filters by ""([^""]+)""$")]
    public async Task FiltersByResource(string userName, string resource)
    {
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/bookings");
        await page.GetByRole(AriaRole.Tab, new() { Name = driver.Text("MyBookings_All") }).ClickAsync();
        await Expect(AllRows(page)).ToHaveCountAsync(2);
        await OpenSelectAsync(page, driver.Text("Book_Resource"));
        await page.GetByRole(AriaRole.Option, new() { Name = resource, Exact = true }).ClickAsync();
    }

    [Then(@"^only bookings with ""([^""]+)"" are listed$")]
    public async Task OnlyWithResource(string resource)
    {
        var rows = AllRows(await driver.PageAsync());
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows).ToContainTextAsync(resource);
    }

    /// <summary>A one-hour booking of <see cref="Prusa"/> for <paramref name="userName"/> with total 12.00, marked as paid by the administrator if <paramref name="paid"/>.</summary>
    private async Task<int> BookingWithTotalAsync(string userName, string start, bool paid)
    {
        await driver.CreateResourceAsync(Prusa, configure: r => r.Price = 12m);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        var id = await driver.BookAsync(userName, Prusa, At(start), At(start) + TimeSpan.FromHours(1));
        if (paid)
        {
            var result = await driver.WithAsync<BookingService, BookingResult>(async s => await s.SetPaidAsync(await driver.AdministratorAsync(), id, true));
            Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        }

        return id;
    }

    [Given(@"^""(\w+)"" holds ""View bookings""; one booking with total 12\.00 is paid and one is not$")]
    public async Task PaidAndUnpaid(string viewer)
    {
        await driver.CreateUserAsync(viewer, [Permissions.ViewBookings], act: false);
        await BookingWithTotalAsync("jdoe", "13:00", paid: true);
        await BookingWithTotalAsync("anna", "15:00", paid: false);
    }

    [When(@"^""(\w+)"" filters ""All bookings"" by ""([^""]+)""$")]
    public async Task FiltersByPayment(string userName, string status)
    {
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/bookings");
        await page.GetByRole(AriaRole.Tab, new() { Name = driver.Text("MyBookings_All") }).ClickAsync();
        await Expect(AllRows(page)).ToHaveCountAsync(2);
        await OpenSelectAsync(page, driver.Text("Booking_Payment"));
        await page.GetByRole(AriaRole.Option, new() { Name = status, Exact = true }).ClickAsync();
    }

    [Then(@"^only the unpaid booking is listed$")]
    public async Task OnlyUnpaidListed()
    {
        var rows = AllRows(await driver.PageAsync());
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows).ToContainTextAsync("anna");
        // Not paid since saving: it awaits payment (payment-confirmation) and shows the deadline instead of "not paid".
        var awaiting = Regex.Escape(driver.Text("Payment_AwaitingUntil", "\u0001", CurrencyFormat.Format(12m, "EUR"))).Replace("\u0001", ".+");
        await Expect(rows.GetByTestId("booking-payment")).ToHaveTextAsync(new Regex("^" + awaiting + "$"));
    }

    [Given(@"^""(\w+)"" holds ""View bookings""; one booking is awaiting payment and one is confirmed$")]
    public Task AwaitingAndConfirmed(string viewer) => PaidAndUnpaid(viewer);

    [Then(@"^only the awaiting booking is listed$")]
    public async Task OnlyAwaitingListed()
    {
        var rows = AllRows(await driver.PageAsync());
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows).ToContainTextAsync("anna");
    }

    [Given(@"^""(\w+)"" has a paid booking$")]
    public Task HasPaidBooking(string userName) => BookingWithTotalAsync(userName, "13:00", paid: true);

    /// <summary>The spec writes line breaks as "\n".</summary>
    [Given(@"^a history entry where the note changed from ""([^""]+)"" to ""([^""]+)""$")]
    public async Task NoteChanged(string before, string after)
    {
        await driver.CreateResourceAsync(Prusa);
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync("jdoe", Prusa, At("13:00"), At("14:00"), note: before.Replace("\\n", "\n"));
        await driver.ChangeBookingNoteAsync(_bookingId.Value, after.Replace("\\n", "\n"));
    }

    [When(@"^the user selects the entry$")]
    public async Task SelectHistoryEntry()
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync($"/bookings/{_bookingId}");
        await page.Locator(".mud-expand-panel-header")
            .Filter(new() { HasText = driver.Text("Booking_History_Changed", driver.Text("Booking_Field_Note")) }).ClickAsync();
    }

    [Then(@"^""− ([^""]+)"" is shown as removed, ""\+ ([^""]+)"" as added and ""([^""]+)"" plain$")]
    public async Task NoteDiff(string removed, string added, string plain)
    {
        var diff = (await driver.PageAsync()).Locator(".diff");
        await Expect(diff.Locator(".removed")).ToHaveTextAsync(new Regex("^−\\s+" + Regex.Escape(removed) + "$"));
        await Expect(diff.Locator(".added")).ToHaveTextAsync(new Regex("^\\+\\s+" + Regex.Escape(added) + "$"));
        await Expect(diff.Locator("div:not(.removed):not(.added)").Filter(new() { HasText = plain })).ToHaveTextAsync(new Regex("^\\s*" + Regex.Escape(plain) + "$"));
    }

    /// <summary>The event is Monday 13:00–15:00.</summary>
    [Given(@"^""(\w+)"" is responsible for the event ""([^""]+)"" that uses ""([^""]+)""$")]
    public async Task ResponsibleForEvent(string userName, string name, string resource)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await driver.CreateEventAsync(new EventInput(name, null, At("13:00"), At("15:00"), null, null, driver.User(userName).Id,
            [new EventResourceInput(driver.Resource(resource), EventResourceMode.Use, null)]));
    }

    [Then(@"^no booking of ""([^""]+)"" is listed$")]
    public async Task NoBookingListed(string resource)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("MyBookings_None"))).ToBeVisibleAsync();
        await Expect(MyRows(page).Filter(new() { HasText = resource })).ToHaveCountAsync(0);
    }

    /// <summary>The event uses "Laser cutter" Monday 13:00–15:00 with responsible "assistant".</summary>
    [Given(@"^""(\w+)"" holds ""View bookings"" and the event ""([^""]+)"" uses ""([^""]+)""$")]
    public async Task ViewerAndEvent(string userName, string name, string resource)
    {
        await driver.CreateUserAsync(userName, [Permissions.ViewBookings], act: false);
        await ResponsibleForEvent("assistant", name, resource);
    }

    [Then(@"^the booking of ""([^""]+)"" shows ""([^""]+)"" and no user$")]
    public async Task EventBookingInAll(string resource, string label)
    {
        var row = AllRows(await driver.PageAsync()).Filter(new() { HasText = resource });
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row.GetByTestId("booking-event")).ToHaveTextAsync(label);
        await Expect(row).Not.ToContainTextAsync("assistant");
    }

    [When(@"^""(\w+)"" opens the details page of the event's booking$")]
    public async Task OpensEventBookingDetails(string userName)
    {
        await driver.SignInAsync(userName);
        await using var db = await driver.DbAsync();
        var id = await db.Bookings.Where(b => b.EventId != null).Select(b => b.Id).SingleAsync();
        await driver.GotoAsync($"/bookings/{id}");
    }

    [Then(@"^the page shows ""([^""]+)"" without ""Cancel"" or ""Edit""$")]
    public async Task EventBookingDetails(string label)
    {
        var page = await driver.PageAsync();
        await Expect(page.Locator("tr").Filter(new() { Has = page.Locator("th", new() { HasTextString = driver.Text("Booking_For") }) }).First)
            .ToContainTextAsync(label);
        await Expect(page.GetByTestId("event-booking")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel") })).ToHaveCountAsync(0);
        await Expect(page.GetByText(driver.Text("Booking_Edit"), new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Given(@"^""(\w+)"" has a booking with ID (\d+)$")]
    public async Task BookingWithId(string userName, int id)
    {
        await driver.CreateResourceAsync(Prusa);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await driver.SetNextBookingIdAsync(id);
        Assert.Equal(id, await driver.BookAsync(userName, Prusa, At("13:00"), At("14:00")));
    }

    /// <summary>Both bookings are for "jdoe", today, one after the other.</summary>
    [Given(@"^""(\w+)"" holds ""([^""]+)"" and bookings with ID (\d+) and (\d+) exist$")]
    public async Task ViewerAndBookingIds(string viewer, string permission, int first, int second)
    {
        Assert.Equal(first + 1, second);
        await driver.CreateUserAsync(viewer, [SlotterDriver.Permission(permission)], act: false);
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.CreateResourceAsync(Prusa);
        await driver.SetNextBookingIdAsync(first);
        Assert.Equal(first, await driver.BookAsync("jdoe", Prusa, At("13:00"), At("14:00")));
        Assert.Equal(second, await driver.BookAsync("jdoe", Prusa, At("14:00"), At("15:00")));
    }

    [When(@"^""(\w+)"" opens ""All bookings""$")]
    public async Task OpensAllBookings(string userName)
    {
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/bookings");
        await page.GetByRole(AriaRole.Tab, new() { Name = driver.Text("MyBookings_All") }).ClickAsync();
        await Expect(AllRows(page).First).ToBeVisibleAsync();
    }

    [When(@"^""(\w+)"" searches ""([^""]+)"" in ""All bookings""$")]
    public async Task SearchesAllBookings(string userName, string text)
    {
        await OpensAllBookings(userName);
        await (await driver.PageAsync()).GetByLabel(driver.Text("AllBookings_Search")).FillAsync(text);
    }

    [Then(@"^the bookings show the IDs (\d+) and (\d+)$")]
    public async Task BookingsShowIds(int first, int second) =>
        await Expect(Cell(AllRows(await driver.PageAsync()), "Booking_Field_Id"))
            .ToHaveTextAsync([first.ToString(System.Globalization.CultureInfo.InvariantCulture), second.ToString(System.Globalization.CultureInfo.InvariantCulture)]);

    [Then(@"^only the booking with ID (\d+) is listed$")]
    public async Task OnlyBookingWithId(int id)
    {
        var rows = AllRows(await driver.PageAsync());
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(Cell(rows, "Booking_Field_Id")).ToHaveTextAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>The list has no ID column, and no cell holds the ID alone.</summary>
    [Then(@"^the booking does not show its ID$")]
    public async Task BookingShowsNoId()
    {
        var page = await driver.PageAsync();
        var rows = MyRows(page);
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(page.Locator(".mud-table").First.Locator("th").GetByText(driver.Text("Booking_Field_Id"), new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(Cell(rows, "Booking_Field_Id")).ToHaveCountAsync(0);
        await Expect(rows.Locator("td").GetByText(driver.LastBookingId!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), new() { Exact = true }))
            .ToHaveCountAsync(0);
    }

    [Then(@"^the details page shows the ID (\d+)$")]
    public async Task DetailsShowId(int id)
    {
        var row = (await driver.PageAsync()).GetByTestId("booking-id");
        await Expect(row.Locator("th")).ToHaveTextAsync(driver.Text("Booking_Field_Id"));
        await Expect(row.Locator("td")).ToHaveTextAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>The spec names the app's Monday; the resource is open around the clock.</summary>
    [Given(@"^""(\w+)"" has a booking (\w+ \d+ \w+ \d{4}) (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task BookingOnDay(string userName, string day, string start, string end) => BookingFromTo(userName, day, start, day, end);

    [Given(@"^""(\w+)"" has a booking from (\w+ \d+ \w+ \d{4}) (\d\d:\d\d) to (\w+ \d+ \w+ \d{4}) (\d\d:\d\d)$")]
    public async Task BookingFromTo(string userName, string startDay, string start, string endDay, string end)
    {
        await AroundTheClockAsync(Prusa);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await driver.BookAsync(userName, Prusa, SpecDay(startDay) + TimeSpan.Parse(start), SpecDay(endDay) + TimeSpan.Parse(end));
    }

    /// <summary>The own booking shows <paramref name="text"/> as a whole value, e.g. its interval or its payment status.</summary>
    [Then(@"^the booking shows ""([^""]+)""$")]
    public async Task BookingShows(string text)
    {
        var rows = MyRows(await driver.PageAsync());
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows.GetByText(text, new() { Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>The cell of the column titled with resx key <paramref name="label"/>.</summary>
    private ILocator Cell(ILocator rows, string label) => rows.Locator($"td[data-label='{driver.Text(label)}']");

    /// <summary>Rows of the own bookings: the first table, before the event registrations and the view "All bookings".</summary>
    private static ILocator MyRows(IPage page) => page.Locator(".mud-table").First.Locator("tbody tr");

    private ILocator AllRows(IPage page) =>
        page.Locator(".mud-table").Filter(new() { Has = page.GetByText(driver.Text("Booking_BookedBy"), new() { Exact = true }) }).Locator("tbody tr");
}

[Binding]
public sealed class BookingsMadeForOthersHook(SlotterDriver driver)
{
    /// <summary>
    /// The scenario's Given step ("holds Book for others but not View bookings") is generic; the bookings it implies are arranged when
    /// "assistant" opens the list: one for "assistant" by the administrator, one for "jdoe" by "assistant".
    /// </summary>
    /// <remarks>A separate class: a scenario scope on a method adds to the feature scope of its class instead of narrowing it.</remarks>
    [BeforeScenario(Order = 20000)]
    [Scope(Feature = "booking-ui", Scenario = "No tab for bookings made for others")]
    public void Arrange() =>
        driver.BeforeOpen = async path =>
        {
            if (path != "/bookings" || driver.HasUser("jdoe"))
            {
                return;
            }

            Assert.Equal("assistant", driver.Actor);
            await driver.CreateResourceAsync("Prusa MK4");
            await driver.CreateResourceAsync("Laser cutter");
            await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
            await driver.BookAsync("assistant", "Prusa MK4", driver.Day(0, 13), driver.Day(0, 14), bookedBy: SlotterDriver.AdminName);
            await driver.BookAsync("jdoe", "Laser cutter", driver.Day(0, 13), driver.Day(0, 14), bookedBy: "assistant");
        };
}
