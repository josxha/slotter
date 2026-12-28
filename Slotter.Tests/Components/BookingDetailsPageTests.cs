using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;
using Slotter.Data;
using Slotter.Events;

namespace Slotter.Tests.Components;

/// <summary>The booking page: details, history and cancellation (booking-ui).</summary>
public sealed class BookingDetailsPageTests : PageTestContext
{
    private ApplicationUser _ben = default!;
    private int _laser;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        _laser = await ResourceAsync("Laser cutter");
        _ben = await App.CreateUserAsync("ben", Permissions.BookResources);
    }

    private IRenderedComponent<BookingDetailsPage> Render(int id)
    {
        var page = RenderPage<BookingDetailsPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("table");
        return page;
    }

    [Fact]
    public async Task Owner_sees_the_booking_id()
    {
        var id = await BookAsync(_ben, _laser, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        await ActAsAsync(_ben);

        var page = Render(id);

        var row = page.Find("[data-testid='booking-id']");
        Assert.Equal("ID", row.QuerySelector("th")!.TextContent.Trim());
        Assert.Equal(id.ToString(System.Globalization.CultureInfo.InvariantCulture), row.QuerySelector("td")!.TextContent.Trim());
    }

    [Fact]
    public async Task Back_returns_to_the_calendar_it_was_opened_from()
    {
        var id = await BookAsync(_ben, _laser, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        Assert.Equal("bookings", BackHref(Render(id)));

        Navigation.NavigateTo($"bookings/{id}?returnUrl=calendar%3Fdate%3D2027-01-05");
        var page = Render(id);

        Assert.Equal("calendar?date=2027-01-05", BackHref(page));
        Assert.Equal($"bookings/{id}/edit?returnUrl=calendar%3Fdate%3D2027-01-05",
            page.Find("a[href*='/edit']").GetAttribute("href"));
    }

    private static string? BackHref(IRenderedComponent<BookingDetailsPage> page) => page.Find("a[aria-label='Back']").GetAttribute("href");

    [Fact]
    public async Task Changed_resource_is_named_in_the_history()
    {
        var printer = await ResourceAsync("3D printer");
        var id = await BookAsync(_ben, _laser, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        var request = new BookingRequest(_ben.Id, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14), printer, []);
        Assert.True((await WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(User, id, null, request))).Succeeded);

        var page = Render(id);

        page.WaitForAssertion(() => Assert.Contains("Changed: Resource", page.Markup));
        Assert.Contains("3D printer", page.Markup);
    }

    [Fact]
    public async Task Changed_booking_shows_who_changed_it_and_is_cancelled_after_confirmation()
    {
        var id = await BookAsync(_ben, _laser, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        var request = new BookingRequest(_ben.Id, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(15), _laser, [], "Bring material");
        Assert.True((await WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(User, id, null, request))).Succeeded);
        var page = Render(id);
        Assert.Contains("Last changed by", page.Markup);
        Assert.Contains("Bring material", page.Markup);

        var cancel = ClickAsync(page, "Cancel booking");
        await AnswerDialogAsync("Cancel booking");
        await cancel;

        Assert.Contains("Booking cancelled.", StatusMessages());
        page.WaitForAssertion(() => Assert.Contains("Cancelled on", page.Markup));
        Assert.True(await DbAsync(db => db.Bookings.AnyAsync(b => b.Id == id && b.CancelledAt != null)));
    }

    [Fact]
    public async Task Own_booking_is_cancelled_by_its_user()
    {
        var id = await BookAsync(_ben, _laser, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        await ActAsAsync(_ben);
        var page = Render(id);

        var cancel = ClickAsync(page, "Cancel booking");
        await AnswerDialogAsync("Cancel booking");
        await cancel;

        Assert.Contains("Booking cancelled.", StatusMessages());
    }

    [Fact]
    public async Task Event_booking_links_to_the_event()
    {
        var input = new EventInput("Laser course", null, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(15), null, null, User.UserId(),
            [new EventResourceInput(_laser, EventResourceMode.Use, null)]);
        var ev = (await WithAsync<EventService, EventResult>(s => s.SaveAsync(User, null, null, input, null))).Id!.Value;
        var id = await DbAsync(db => db.Bookings.Where(b => b.EventId == ev).Select(b => b.Id).SingleAsync());

        var page = Render(id);

        Assert.Contains("Laser course", page.Find("[data-testid='event-booking']").TextContent);
        Assert.NotNull(page.Find($"[data-testid='event-booking'] a[href='events/{ev}']"));
        Assert.Contains("Event: Laser course", page.FindAll("tr").Single(r => r.QuerySelector("th")?.TextContent == "For").TextContent);
    }

    [Fact]
    public async Task Prices_per_hour_and_per_day_are_shown_with_their_units()
    {
        var machine = await ResourceAsync("Sewing machine", r => (r.Price, r.PriceUnit) = (24m, PriceUnit.Day));
        var id = await BookAsync(_ben, machine, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        await DbAsync(db => db.Bookings.Where(b => b.Id == id).ExecuteUpdateAsync(u => u.SetProperty(b => b.PricePerHour, 0.5m)));

        var page = Render(id);

        var row = page.FindAll("tbody tr").First(r => r.TextContent.Contains("Sewing machine"));
        Assert.Contains("€0.50 / hour + €24.00 / day", row.TextContent);
        Assert.Contains("€1.50", row.TextContent);
    }

    [Fact]
    public async Task Staff_marks_a_booking_with_a_total_paid_and_back()
    {
        var printer = await ResourceAsync("Printer", r => r.Price = 12m);
        var id = await BookAsync(_ben, printer, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        var page = Render(id);
        Assert.Equal("Payment not paid, €12.00 open", Payment(page));
        // Staff without wallet offer: the hint names the manual payment.
        Assert.Matches(@"^Awaiting payment until .+, €12\.00 open\. Pay it before the deadline;", Alert(page, "awaiting-payment"));

        var mark = ClickAsync(page, "Mark as paid");
        await AnswerDialogAsync("Mark as paid");
        await mark;

        page.WaitForAssertion(() => Assert.StartsWith("Payment paid€12.00 manual", Payment(page)));
        Assert.Empty(page.FindAll("[data-testid='awaiting-payment']"));
        // History: the change of the payment field, from "not paid" to "paid".
        Assert.Contains(page.FindAll(".mud-typography-subtitle2"), e => e.TextContent.Trim() == "Payment");

        await ClickAsync(page, "Mark as not paid");

        page.WaitForAssertion(() => Assert.StartsWith("Payment not paid, €12.00 open", Payment(page)));
        Assert.Contains(page.FindAll("button"), b => b.TextContent.Trim() == "Mark as paid");
    }

    [Fact]
    public async Task Payment_of_a_deleted_booking_shows_the_problem()
    {
        var printer = await ResourceAsync("Printer", r => r.Price = 12m);
        var id = await BookAsync(_ben, printer, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        var page = Render(id);
        await DbAsync(db => db.Bookings.Where(b => b.Id == id).ExecuteDeleteAsync());

        var mark = ClickAsync(page, "Mark as paid");
        await AnswerDialogAsync("Mark as paid");
        await mark;

        Assert.Contains("Booking not found.", StatusMessages());
        Assert.False(await DbAsync(db => db.Payments.AnyAsync()));
    }

    [Fact]
    public async Task Free_booking_and_its_user_get_no_payment_button()
    {
        var kiln = await ResourceAsync("Kiln", r => r.Price = 0m);
        var free = await BookAsync(_ben, kiln, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        var priced = await BookAsync(_ben, _laser, Monday.AddDays(2).AddHours(13), Monday.AddDays(2).AddHours(14));

        var page = Render(free);
        Assert.Empty(page.FindAll("[data-testid='booking-payment']"));
        Assert.Empty(page.FindAll("[data-testid='booking-payment-toggle']"));

        await ActAsAsync(_ben);
        page = Render(priced);
        Assert.Equal("Payment not paid, €5.00 open", Payment(page));
        Assert.Empty(page.FindAll("[data-testid='booking-payment-toggle']"));
    }

    [Fact]
    public async Task Booking_not_paid_in_time_shows_the_reason()
    {
        var id = await BookAsync(_ben, _laser, Monday.AddDays(3).AddHours(13), Monday.AddDays(3).AddHours(14));
        Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(1, await WithAsync<BookingService, int>(s => s.ExpireUnpaidAsync()));

        var page = Render(id);

        Assert.Contains("not paid in time", page.Find(".mud-alert-text-warning").TextContent);
        Assert.Empty(page.FindAll("[data-testid='awaiting-payment']"));
    }

    private static string Alert(IRenderedComponent<BookingDetailsPage> page, string testId) =>
        System.Text.RegularExpressions.Regex.Replace(page.Find($"[data-testid='{testId}']").TextContent, @"\s+", " ").Trim();

    private static string Payment(IRenderedComponent<BookingDetailsPage> page) =>
        System.Text.RegularExpressions.Regex.Replace(page.Find("[data-testid='booking-payment']").TextContent, @"\s+", " ").Trim();

    [Fact]
    public void Unknown_booking_shows_not_found()
    {
        var page = RenderPage<BookingDetailsPage>(p => p.Add(x => x.Id, 999));

        page.WaitForAssertion(() => Assert.Contains("Booking not found.", page.Markup));
    }
}
