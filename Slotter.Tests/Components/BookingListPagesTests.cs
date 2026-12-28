using System.Text.RegularExpressions;
using Bunit;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;
using Slotter.Data;

namespace Slotter.Tests.Components;

/// <summary>The lists of own and all bookings: ID column, payment column and payment filter (booking-ui).</summary>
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
        var laser = await ResourceAsync("Laser cutter", r => r.Price = 12m);
        var printer = await ResourceAsync("Printer", r => r.Price = 0m);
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

    /// <summary>Paid, awaiting payment with its deadline and open amount (the unpaid booking was saved without payment), free.</summary>
    private void AssertPayments(Dictionary<int, string> column)
    {
        Assert.Equal(("paid", ""), (column[_paid], column[_free]));
        Assert.Matches(@"^Awaiting payment until .+, €12\.00 open$", column[_unpaid]);
    }

    [Fact]
    public async Task Own_bookings_show_the_payment_status()
    {
        await ActAsAsync(_ben);

        var page = RenderPage<MyBookings>();

        page.WaitForAssertion(() => Assert.Equal(3, PaymentColumn(page).Count));
        AssertPayments(PaymentColumn(page));
    }

    [Fact]
    public async Task All_bookings_filter_by_payment_status()
    {
        var page = RenderPage<AllBookingsList>();
        page.WaitForAssertion(() => Assert.Equal(3, PaymentColumn(page).Count));
        AssertPayments(PaymentColumn(page));

        await SelectAsync(page, "Payment", "paid");
        page.WaitForAssertion(() => Assert.Equal([_paid], PaymentColumn(page).Keys));

        await SelectAsync(page, "Payment", "not paid");
        page.WaitForAssertion(() => Assert.Equal([_unpaid], PaymentColumn(page).Keys));

        await SelectAsync(page, "Payment", "awaiting payment");
        page.WaitForAssertion(() => Assert.Equal([_unpaid], PaymentColumn(page).Keys));

        await SelectAsync(page, "Payment", "all");
        page.WaitForAssertion(() => Assert.Equal(3, PaymentColumn(page).Count));
    }

    /// <summary>Texts of the cells labelled "ID", by row.</summary>
    private static List<string> IdColumn<TPage>(IRenderedComponent<TPage> page) where TPage : Microsoft.AspNetCore.Components.IComponent =>
        page.FindAll("td[data-label='ID']").Select(c => c.TextContent.Trim()).ToList();

    [Fact]
    public async Task Own_bookings_do_not_show_the_id()
    {
        await ActAsAsync(_ben);

        var page = RenderPage<MyBookings>();

        page.WaitForAssertion(() => Assert.Equal(3, PaymentColumn(page).Count));
        Assert.Empty(IdColumn(page));
        Assert.DoesNotContain(page.FindAll("th"), th => th.TextContent.Trim() == "ID");
    }

    [Fact]
    public void All_bookings_show_the_id()
    {
        var page = RenderPage<AllBookingsList>();

        page.WaitForAssertion(() => Assert.Equal(3, PaymentColumn(page).Count));
        Assert.Equal(new[] { _paid, _free, _unpaid }.Select(id => id.ToString(System.Globalization.CultureInfo.InvariantCulture)).Order(), IdColumn(page).Order());
    }

    [Fact]
    public async Task Event_bookings_show_the_event_in_all_bookings_and_are_not_in_own_bookings()
    {
        var laser = await ResourceAsync("Engraver", r => r.Price = 0m);
        var input = new Slotter.Events.EventInput("Laser course", null, Monday.AddDays(2).AddHours(13), Monday.AddDays(2).AddHours(15), null, null,
            _ben.Id, [new Slotter.Events.EventResourceInput(laser, Slotter.Events.EventResourceMode.Use, null)]);
        Assert.True((await WithAsync<Slotter.Events.EventService, Slotter.Events.EventResult>(s => s.SaveAsync(User, null, null, input, null))).Succeeded);

        var all = RenderPage<AllBookingsList>();
        all.WaitForAssertion(() => Assert.Equal("Event: Laser course", all.Find("[data-testid='booking-event']").TextContent.Trim()));

        await ActAsAsync(_ben);
        var mine = RenderPage<MyBookings>();
        mine.WaitForAssertion(() => Assert.Equal(3, PaymentColumn(mine).Count));
    }
}
