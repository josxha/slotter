using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookables;
using Slotter.Components.Pages.Bookings;
using Slotter.Data;
using Slotter.Tests.Authorization;
using Slotter.Wallets;

namespace Slotter.Tests.Components;

/// <summary>
/// Loan actions on the details page, the loans pages and lending settings (lending-ui). "Camera" is lendable, 10.00 per day; "desk" holds
/// "Complete bookings" and "Book for others".
/// </summary>
public sealed class LoanPagesTests : PageTestContext
{
    private ApplicationUser _admin = default!;
    private ApplicationUser _jdoe = default!;
    private ApplicationUser _desk = default!;
    private int _camera;

    /// <summary>Wait for dialog updates that load the extension amount; generous for loaded CI runners.</summary>
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _admin = await SignInAsync("admin", [.. Permissions.All]);
        _camera = await ResourceAsync("Camera", r =>
        {
            (r.Price, r.PriceUnit, r.SlotMinutes, r.EndRule, r.Lendable) = (10m, PriceUnit.Day, 60, EndRule.EndInLaterOpening, true);
            (r.LateFeeKind, r.LateFee, r.LateFeeUnit) = (LateFeeKind.Amount, 5m, PriceUnit.Day);
            r.FieldAssignments = TestFields.Assign(
            [
                new() { Label = "Device complete and working", Type = BookingAttributeType.Checkbox, Phase = BookingFieldPhase.HandOver },
            ]);
        });
        _jdoe = await App.CreateUserAsync("jdoe", Permissions.BookResources);
        _desk = await App.CreateUserAsync("desk", Permissions.CompleteBookings, Permissions.BookForOthers);
    }

    /// <summary>A loan of "Camera" for jdoe Monday 13:00 to Wednesday 13:00, with the device "Tripod".</summary>
    private async Task<int> LoanAsync()
    {
        var request = new BookingRequest(_jdoe.Id, Monday.AddHours(13), Monday.AddDays(2).AddHours(13), _camera, [], Devices: ["Tripod"]);
        var result = await WithAsync<BookingService, BookingResult>(s => s.CreateAsync(AccessControlFixture.Principal(_jdoe), request));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        return result.Id!.Value;
    }

    private async Task HandOverAsync(int id)
    {
        var result = await WithAsync<BookingService, BookingResult>(s => s.HandOverAsync(AccessControlFixture.Principal(_desk), id, null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    private IRenderedComponent<BookingDetailsPage> Details(int id)
    {
        var page = RenderPage<BookingDetailsPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='loan-state']");
        return page;
    }

    private static Task CheckAsync<TComponent>(IRenderedComponent<TComponent> cut, string text) where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        cut.InvokeAsync(() => cut.FindAll("label").Single(l => l.QuerySelector("input[type='checkbox']") is not null && l.TextContent.Trim() == text)
            .QuerySelector("input")!.ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true }));

    [Fact]
    public async Task Desk_hands_over_from_the_details_page()
    {
        var id = await LoanAsync();
        Clock.SetLocal(Monday.AddHours(12));
        await ActAsAsync(_desk);
        var page = Details(id);
        Assert.Contains("reserved", page.Find("[data-testid='loan-state']").TextContent);
        Assert.Contains("Tripod", page.Find("[data-testid='loan-devices']").TextContent);

        var open = ClickAsync(page, "Hand over");
        Dialogs!.WaitForElement("[data-testid='hand-over-dialog']");
        await CheckAsync(Dialogs!, "Device complete and working");
        await ClickAsync(Dialogs!, "Hand over");
        await open;

        Assert.Contains("The loan has been handed over.", StatusMessages());
        page.WaitForAssertion(() => Assert.Contains("lent", page.Find("[data-testid='loan-state']").TextContent));
        Assert.Contains("Device complete and working: Yes", page.Find("[data-testid='loan-hand-over']").TextContent);
        Assert.Contains("desk", page.Find("[data-testid='loan-hand-over']").TextContent);
        Assert.Empty(page.FindAll("[data-testid='hand-over']"));
    }

    [Fact]
    public async Task User_extends_from_the_details_page_and_pays_from_the_wallet()
    {
        var id = await LoanAsync();
        Clock.SetLocal(Monday.AddHours(12));
        await HandOverAsync(id);
        Assert.True((await WithAsync<WalletService, WalletResult>(s => s.CreditAsync(AccessControlFixture.Principal(_admin), _jdoe.Id, 50m, "Top-up"))).Succeeded);
        Clock.SetLocal(Monday.AddDays(1).AddHours(12));
        await ActAsAsync(_jdoe);
        var page = Details(id);
        Assert.Empty(page.FindAll("[data-testid='hand-over']"));

        var open = ClickAsync(page, "Extend");
        Dialogs!.WaitForElement("[data-testid='extend-dialog']");
        Dialogs!.WaitForAssertion(() => Assert.Contains("Added amount: €10.00", Dialogs!.Find("[data-testid='extend-added']").TextContent));
        Assert.Contains("Pay from wallet", Dialogs!.Find("[data-testid='extend-dialog']").TextContent);
        await ClickAsync(Dialogs!, "Extend");
        await open;

        Assert.Contains("The loan has been extended.", StatusMessages());
        var booking = await DbAsync(db => db.Bookings.SingleAsync(b => b.Id == id));
        Assert.Equal(Monday.AddDays(3).AddHours(13), booking.End);
        Assert.Equal(30m, booking.Total);
    }

    [Fact]
    public async Task Return_shows_the_late_fee_with_the_choice_to_waive_it()
    {
        var id = await LoanAsync();
        Clock.SetLocal(Monday.AddHours(12));
        await HandOverAsync(id);
        Clock.SetLocal(Monday.AddDays(3).AddHours(12));
        await ActAsAsync(_desk);
        var page = Details(id);
        Assert.Contains("overdue", page.Find("[data-testid='loan-state']").TextContent);

        var open = ClickAsync(page, "Return");
        Dialogs!.WaitForElement("[data-testid='complete-dialog']");
        Assert.Contains("Late fee: €5.00", Dialogs!.Find("[data-testid='late-fee']").TextContent);
        Assert.NotEmpty(Dialogs!.FindAll("[data-testid='waive-late-fee']"));
        await ClickAsync(Dialogs!, "Return");
        await open;

        Assert.Contains("The loan has been returned.", StatusMessages());
        page.WaitForAssertion(() => Assert.Contains("returned", page.Find("[data-testid='loan-state']").TextContent));
        Assert.Contains("5.00", page.Find("tr[data-testid='late-fee']").TextContent);
    }

    [Fact]
    public async Task Desk_changes_the_devices()
    {
        var id = await LoanAsync();
        await ActAsAsync(_desk);
        var page = Details(id);

        var open = ClickAsync(page, "Change devices");
        Dialogs!.WaitForElement("[data-testid='loan-devices']");
        await FillAsync(Dialogs!, "Further devices", "Tripod\nLens");
        await ClickAsync(Dialogs!, "Save");
        await open;

        page.WaitForAssertion(() => Assert.Contains("Lens", page.Find("[data-testid='loan-devices']").TextContent));
    }

    [Fact]
    public async Task Loans_page_lists_loans_and_lists_show_the_state()
    {
        var id = await LoanAsync();
        Clock.SetLocal(Monday.AddHours(12));
        await HandOverAsync(id);
        Clock.SetLocal(Monday.AddDays(2).AddHours(14));
        await ActAsAsync(_desk);

        var loans = RenderPage<Loans>();
        loans.WaitForAssertion(() => Assert.Contains("overdue", loans.Find("[data-testid='loans']").TextContent));
        Assert.Contains("Camera", loans.Find("[data-testid='loans']").TextContent);
        Assert.Contains("Tripod", loans.Find("[data-testid='loans']").TextContent);
        Assert.NotEmpty(loans.FindAll("[data-testid='new-loan']"));

        await ActAsAsync(_jdoe);
        var mine = RenderPage<MyBookings>();
        mine.WaitForAssertion(() => Assert.Contains("overdue", mine.Find("[data-testid='loan-state-chip']").TextContent));
    }

    [Fact]
    public async Task New_loan_without_a_resource()
    {
        await ActAsAsync(_desk);
        var page = RenderPage<NewLoan>();
        page.WaitForElement("[data-testid='loan-save']");

        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.Contains("Choose a user.", page.Markup));

        await TypeAsync(page, "For", "jdoe");
        Popovers!.WaitForAssertion(() => Assert.Contains(Popovers!.FindAll(".mud-list-item"), i => i.TextContent.Contains("jdoe")));
        await Popovers!.InvokeAsync(() => Popovers!.FindAll(".mud-list-item").First(i => i.TextContent.Contains("jdoe")).ClickAsync(new()));
        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.Contains("Enter at least one device.", page.Markup));

        await FillAsync(page, "Further devices", "Soldering iron");
        await ClickAsync(page, "Save");

        await EventuallyAsync(() => DbAsync(db => db.Bookings.AnyAsync(b => b.ResourceId == null && b.ResourceName == "Soldering iron")));
        Assert.EndsWith("/bookings/" + await DbAsync(db => db.Bookings.Select(b => b.Id).SingleAsync()), Navigation.Uri);
    }

    [Fact]
    public async Task Booking_page_asks_for_devices_of_a_lendable_resource()
    {
        var edit = await ResourceAsync("Drill");
        await ActAsAsync(_admin);
        var form = RenderPage<ResourceEdit>(p => p.Add(x => x.Id, edit));
        form.WaitForElement("[data-testid='lending-settings']");
        Assert.Contains("Not lendable", form.Find("[data-testid='lending-settings']").TextContent);

        var camera = RenderPage<ResourceEdit>(p => p.Add(x => x.Id, _camera));
        camera.WaitForElement("[data-testid='lendable']");
        Assert.NotEmpty(camera.FindAll("[data-testid='late-fee-kind']"));
    }

    [Fact]
    public async Task Desk_extends_with_a_manual_payment_after_a_conflict()
    {
        var id = await LoanAsync();
        Clock.SetLocal(Monday.AddHours(12));
        await HandOverAsync(id);
        await BookAsync(_admin, _camera, Monday.AddDays(3).AddHours(13), Monday.AddDays(3).AddHours(14));
        Clock.SetLocal(Monday.AddDays(1).AddHours(12));
        await ActAsAsync(_desk);
        var page = Details(id);

        var open = ClickAsync(page, "Extend");
        Dialogs!.WaitForElement("[data-testid='payment-details']", Wait);
        await FillAsync(Dialogs!, "Payment details", "Receipt 7");
        await FillAsync(Dialogs!, "New end time", "14:00");
        Dialogs!.WaitForAssertion(() => Assert.Contains("€10.42", Dialogs!.Find("[data-testid='extend-added']").TextContent), Wait);
        await ClickAsync(Dialogs!, "Extend");
        Dialogs!.WaitForAssertion(() => Assert.Contains("is already booked", Dialogs!.Find("[data-testid='extend-dialog']").TextContent), Wait);

        await FillAsync(Dialogs!, "New end time", "13:00");
        Dialogs!.WaitForAssertion(() => Assert.Contains("€10.00", Dialogs!.Find("[data-testid='extend-added']").TextContent), Wait);
        await ClickAsync(Dialogs!, "Extend");
        await open;

        var booking = await DbAsync(db => db.Bookings.SingleAsync(b => b.Id == id));
        Assert.Equal(Monday.AddDays(3).AddHours(13), booking.End);
        Assert.Equal("Receipt 7", await DbAsync(db => db.Payments.Where(p => p.Details != null).Select(p => p.Details).FirstAsync()));
    }

    [Fact]
    public async Task Desk_extends_a_loan_without_a_resource_with_an_added_amount()
    {
        var created = await WithAsync<BookingService, BookingResult>(s => s.CreateLoanAsync(AccessControlFixture.Principal(_desk),
            new LoanRequest(_jdoe.Id, Monday.AddHours(10), Monday.AddDays(2).AddHours(10), ["Soldering iron"], 5m)));
        Assert.True(created.Succeeded);
        await ActAsAsync(_desk);
        var page = Details(created.Id!.Value);

        var open = ClickAsync(page, "Extend");
        Dialogs!.WaitForElement("[data-testid='extend-amount']", Wait);
        await FillAsync(Dialogs!, "Added amount", "2");
        Dialogs!.WaitForElement("[data-testid='payment-details']", Wait);
        await ClickAsync(Dialogs!, "Extend");
        await open;

        var booking = await DbAsync(db => db.Bookings.SingleAsync(b => b.Id == created.Id));
        Assert.Equal(7m, booking.ManualPrice);
        Assert.Equal(Monday.AddDays(3).AddHours(10), booking.End);
    }

    [Fact]
    public async Task Hand_over_of_a_loan_without_a_resource_needs_a_device()
    {
        var created = await WithAsync<BookingService, BookingResult>(s => s.CreateLoanAsync(AccessControlFixture.Principal(_desk),
            new LoanRequest(_jdoe.Id, Monday.AddHours(13), Monday.AddDays(2).AddHours(13), ["Soldering iron"])));
        Clock.SetLocal(Monday.AddHours(12));
        await ActAsAsync(_desk);
        var page = Details(created.Id!.Value);

        var open = ClickAsync(page, "Hand over");
        Dialogs!.WaitForElement("[data-testid='hand-over-dialog']", Wait);
        await FillAsync(Dialogs!, "Further devices", "");
        await ClickAsync(Dialogs!, "Hand over");
        Dialogs!.WaitForAssertion(() => Assert.Contains("Enter at least one device.", Dialogs!.Markup), Wait);

        await FillAsync(Dialogs!, "Further devices", "Soldering iron");
        await ClickAsync(Dialogs!, "Hand over");
        await open;
        Assert.NotNull(await DbAsync(db => db.Bookings.Where(b => b.Id == created.Id).Select(b => b.HandedOverAt).SingleAsync()));
    }

    [Fact]
    public async Task Desk_pays_an_extension_partly_from_the_wallet()
    {
        var id = await LoanAsync();
        Clock.SetLocal(Monday.AddHours(12));
        await HandOverAsync(id);
        Assert.True((await WithAsync<WalletService, WalletResult>(s => s.CreditAsync(AccessControlFixture.Principal(_admin), _jdoe.Id, 4m, "Top-up"))).Succeeded);
        Clock.SetLocal(Monday.AddDays(1).AddHours(12));
        await ActAsAsync(_desk);
        var page = Details(id);

        var open = ClickAsync(page, "Extend");
        Dialogs!.WaitForElement("[data-testid='extend-added']", Wait);
        Dialogs!.WaitForAssertion(() => Assert.Contains(Dialogs!.FindAll("label"), l => l.TextContent.Trim() == "Manual"), Wait);
        await ChooseAsync(Dialogs!, "Manual");
        Dialogs!.WaitForAssertion(() => Assert.Contains("Use wallet balance (€4.00)", Dialogs!.Markup), Wait);
        await ChooseAsync(Dialogs!, "Use wallet balance (€4.00)");
        await ClickAsync(Dialogs!, "Extend");
        await open;

        Assert.Equal(0m, await WithAsync<WalletService, decimal>(s => s.BalanceAsync(_jdoe.Id)));
    }

    [Fact]
    public async Task Loans_page_without_loans_and_row_click_opens_the_loan()
    {
        await ActAsAsync(_desk);
        var empty = RenderPage<Loans>();
        empty.WaitForAssertion(() => Assert.Contains("No loans to hand over, lent or overdue.", empty.Markup), Wait);

        var id = await LoanAsync();
        var loans = RenderPage<Loans>();
        loans.WaitForAssertion(() => Assert.Contains("Tripod", loans.Find("[data-testid='loans']").TextContent), Wait);
        await loans.InvokeAsync(() => loans.Find("[data-testid='loans'] tbody tr").Click());

        Assert.EndsWith("/bookings/" + id, Navigation.Uri);
    }

    [Fact]
    public async Task Returning_a_paid_loan_late_reopens_the_payment()
    {
        var id = await LoanAsync();
        Clock.SetLocal(Monday.AddHours(12));
        await HandOverAsync(id);
        var desk = AccessControlFixture.Principal(_desk);
        Assert.True((await WithAsync<BookingService, BookingResult>(s => s.SetPaidAsync(desk, id, true))).Succeeded);
        Clock.SetLocal(Monday.AddDays(3).AddHours(12));

        Assert.True((await WithAsync<BookingService, BookingResult>(s => s.CompleteAsync(desk, id, null))).Succeeded);

        var details = (await WithAsync<BookingService, BookingDetails?>(s => s.GetAsync(desk, id)))!;
        Assert.Equal(Slotter.Payments.PaymentStatus.NotPaid, details.Payment!.Status);
    }
}
