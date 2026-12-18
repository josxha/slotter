using System.Text.RegularExpressions;
using Bunit;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;
using Slotter.Data;

namespace Slotter.Tests.Components;

/// <summary>The lists of own and all bookings: payment column and payment filter (booking-ui).</summary>
public sealed class BookingListPagesTests : PageTestContext
{
    private ApplicationUser _ben = default!;
    private int _paid;
    private int _unpaid;
    private int _free;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        var laser = await ResourceAsync("Laser cutter", r => r.PricePerHour = 12m);
        var printer = await ResourceAsync("Printer", r => r.PricePerHour = 0m);
        _ben = await App.CreateUserAsync("ben", Permissions.BookResources);
        var tuesday = Monday.AddDays(1);
        _paid = await BookAsync(_ben, laser, tuesday.AddHours(13), tuesday.AddHours(14));
        _unpaid = await BookAsync(_ben, laser, tuesday.AddHours(15), tuesday.AddHours(16));
        _free = await BookAsync(_ben, printer, tuesday.AddHours(13), tuesday.AddHours(14));
        Assert.True((await WithAsync<BookingService, BookingResult>(s => s.SetPaidAsync(User, _paid, true))).Succeeded);
    }

    /// <summary>Payment column per booking id, from the row's link to the booking.</summary>
    private static Dictionary<int, string> PaymentColumn<TPage>(IRenderedComponent<TPage> page) where TPage : Microsoft.AspNetCore.Components.IComponent =>
        page.FindAll("tr").Where(r => r.QuerySelector("[data-testid='booking-payment']") is not null)
            .ToDictionary(
                r => int.Parse(Regex.Match(r.QuerySelector("a[href^='bookings/']")!.GetAttribute("href")!, @"\d+").Value),
                r => r.QuerySelector("[data-testid='booking-payment']")!.TextContent.Trim());

    [Fact]
    public async Task Own_bookings_show_the_payment_status()
    {
        await ActAsAsync(_ben);

        var page = RenderPage<MyBookings>();

        page.WaitForAssertion(() => Assert.Equal(3, PaymentColumn(page).Count));
        Assert.Equal(new Dictionary<int, string> { [_paid] = "paid", [_unpaid] = "not paid", [_free] = "" }, PaymentColumn(page));
    }

    [Fact]
    public async Task All_bookings_filter_by_payment_status()
    {
        var page = RenderPage<AllBookingsList>();
        page.WaitForAssertion(() => Assert.Equal(3, PaymentColumn(page).Count));
        Assert.Equal(new Dictionary<int, string> { [_paid] = "paid", [_unpaid] = "not paid", [_free] = "" }, PaymentColumn(page));

        await SelectAsync(page, "Payment", "paid");
        page.WaitForAssertion(() => Assert.Equal([_paid], PaymentColumn(page).Keys));

        await SelectAsync(page, "Payment", "not paid");
        page.WaitForAssertion(() => Assert.Equal([_unpaid], PaymentColumn(page).Keys));

        await SelectAsync(page, "Payment", "all");
        page.WaitForAssertion(() => Assert.Equal(3, PaymentColumn(page).Count));
    }
}
