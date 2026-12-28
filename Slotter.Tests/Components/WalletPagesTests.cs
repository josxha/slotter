using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;
using Slotter.Components.Pages.Wallets;
using Slotter.Components.Pages.Events;
using Slotter.Data;
using Slotter.Events;
using Slotter.Payments;
using Slotter.Tests.Authorization;
using Slotter.Wallets;

namespace Slotter.Tests.Components;

/// <summary>Wallet pages, the wallet switch of the payment choice and wallet actions on the booking details page (wallets-ui, booking-ui).</summary>
public sealed class WalletPagesTests : PageTestContext
{
    private ApplicationUser _admin = default!, _jdoe = default!;
    private int _laser;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _admin = await SignInAsync("admin", [.. Permissions.All]);
        // 5.00 per hour.
        _laser = await ResourceAsync("Laser cutter");
        _jdoe = await App.CreateUserAsync("jdoe", Permissions.BookResources);
    }

    private async Task CreditAsync(ApplicationUser user, decimal amount)
    {
        var result = await WithAsync<WalletService, WalletResult>(s => s.CreditAsync(AccessControlFixture.Principal(_admin), user.Id, amount, "Cash top-up"));
        Assert.True(result.Succeeded, result.Problem?.ToString());
    }

    private Task<decimal> BalanceAsync(ApplicationUser user) => WithAsync<WalletService, decimal>(s => s.BalanceAsync(user.Id));

    private async Task<int> BookingAsync(bool useWallet, int hours = 1)
    {
        var start = Monday.AddDays(1).AddHours(13);
        var request = new BookingRequest(_jdoe.Id, start, start.AddHours(hours), _laser, [], UseWallet: useWallet);
        var result = await WithAsync<BookingService, BookingResult>(s => s.CreateAsync(AccessControlFixture.Principal(_jdoe), request));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Own_wallet_lists_balance_and_transactions()
    {
        await CreditAsync(_jdoe, 20m);
        await BookingAsync(useWallet: true);
        await ActAsAsync(_jdoe);

        var page = RenderPage<OwnWallet>();
        page.WaitForElement("[data-testid='wallet-transactions']");
        Assert.Equal("Balance: €15.00", page.Find("[data-testid='wallet-balance']").TextContent.Trim());
        Assert.Equal(["payment", "credit"], page.FindAll("[data-testid='wallet-kind']").Select(k => k.TextContent.Trim()));
        Assert.Contains("Cash top-up", page.Find("[data-testid='wallet-transactions']").TextContent);
    }

    [Fact]
    public async Task Own_wallet_without_transactions_says_so()
    {
        await ActAsAsync(_jdoe);
        var page = RenderPage<OwnWallet>();
        page.WaitForElement("[data-testid='wallet-empty']");
        Assert.Equal("Balance: €0.00", page.Find("[data-testid='wallet-balance']").TextContent.Trim());
    }

    [Fact]
    public async Task Wallet_list_shows_balances_and_finds_users_by_search()
    {
        await CreditAsync(_jdoe, 12m);
        await App.CreateUserAsync("ben");

        var page = RenderPage<WalletList>();
        page.WaitForElement("[data-testid='wallets']");
        Assert.Contains("jdoe", page.Find("[data-testid='wallets']").TextContent);
        Assert.Contains("€12.00", page.Find("[data-testid='wallets']").TextContent);
        Assert.DoesNotContain("ben", page.Find("[data-testid='wallets']").TextContent);

        await TypeAsync(page, "Search", "ben");
        page.WaitForAssertion(() => Assert.Contains("ben", page.Find("[data-testid='wallets']").TextContent));

        await TypeAsync(page, "Search", "nobody");
        page.WaitForElement("[data-testid='wallets-empty']");
    }

    [Fact]
    public async Task Staff_credit_and_debit_from_the_wallet_page()
    {
        var page = RenderPage<WalletPage>(p => p.Add(x => x.UserId, _jdoe.Id));
        page.WaitForElement("[data-testid='wallet-credit']");

        var credit = ClickAsync(page, "Credit");
        Dialogs!.WaitForElement("[data-testid='wallet-amount-input']");
        await FillAsync(Dialogs, "Amount", "50");
        await FillAsync(Dialogs, "Reason", "Cash top-up");
        await AnswerDialogAsync("Save");
        await credit;
        await EventuallyAsync(async () => await BalanceAsync(_jdoe) == 50m);
        page.WaitForAssertion(() => Assert.Equal("Balance: €50.00", page.Find("[data-testid='wallet-balance']").TextContent.Trim()));

        var debit = ClickAsync(page, "Debit");
        Dialogs.WaitForElement("[data-testid='wallet-amount-input']");
        await FillAsync(Dialogs, "Amount", "60");
        await FillAsync(Dialogs, "Reason", "Payout");
        await AnswerDialogAsync("Save");
        Dialogs.WaitForAssertion(() => Assert.Contains("Wallet: balance too low (balance 50.00)", Dialogs.Markup));
        await FillAsync(Dialogs, "Amount", "20");
        await AnswerDialogAsync("Save");
        await debit;
        await EventuallyAsync(async () => await BalanceAsync(_jdoe) == 30m);
    }

    [Fact]
    public async Task Wallet_page_of_an_unknown_user_shows_not_found()
    {
        var page = RenderPage<WalletPage>(p => p.Add(x => x.UserId, "missing"));
        page.WaitForAssertion(() => Assert.Contains("Wallet not found.", page.Markup));
        Assert.Empty(page.FindAll("[data-testid='wallet-credit']"));
    }

    [Fact]
    public void Wallet_switch_shows_the_split_and_is_hidden_with_a_budget()
    {
        var useWallet = false;
        var cut = RenderPage<PaymentChoice>(p => p
            .Add(x => x.Total, 12m)
            .Add(x => x.WalletBalance, 8m)
            .Add(x => x.UseWalletChanged, (bool value) => useWallet = value));

        Assert.Empty(cut.FindAll("[data-testid='wallet-split']"));
        cut.InvokeAsync(() => ChooseAsync(cut, "Use wallet balance (€8.00)"));
        Assert.True(useWallet);

        cut.Render(p => p.Add(x => x.UseWallet, true));
        Assert.Equal("€8.00 from wallet, €4.00 to pay", cut.Find("[data-testid='wallet-split']").TextContent.Trim());

        cut.Render(p => p.Add(x => x.WalletBalance, 20m));
        Assert.Equal("€12.00 from wallet", cut.Find("[data-testid='wallet-split']").TextContent.Trim());

        cut.Render(p => p
            .Add(x => x.Budgets, [new PaymentBudget(1, "Drone prototype", 400m, true)])
            .Add(x => x.Choice, PaymentChoice.ValueOf(1)));
        Assert.Empty(cut.FindAll("[data-testid='use-wallet']"));
    }

    [Fact]
    public void Wallet_switch_is_hidden_without_balance_or_total()
    {
        var cut = RenderPage<PaymentChoice>(p => p.Add(x => x.Total, 12m));
        Assert.Empty(cut.FindAll("[data-testid='use-wallet']"));
        cut.Render(p => p.Add(x => x.Total, 0m).Add(x => x.WalletBalance, 5m));
        Assert.Empty(cut.FindAll("[data-testid='use-wallet']"));
    }

    [Fact]
    public async Task User_pays_an_unpaid_booking_from_the_details_page()
    {
        var id = await BookingAsync(useWallet: false);
        await CreditAsync(_jdoe, 20m);
        await ActAsAsync(_jdoe);

        var page = RenderPage<BookingDetailsPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='pay-from-wallet']");
        Assert.Equal("not paid, €5.00 open", page.Find("[data-testid='payment-status']").TextContent.Trim());
        await ClickAsync(page, "Pay from wallet (€5.00)");

        page.WaitForAssertion(() => Assert.Equal("paid", page.Find("[data-testid='payment-status']").TextContent.Trim()));
        Assert.Equal("€5.00 from wallet", page.Find("[data-testid='payment-wallet']").TextContent.Trim());
        Assert.Empty(page.FindAll("[data-testid='pay-from-wallet']"));
        Assert.Equal(15m, await BalanceAsync(_jdoe));
    }

    [Fact]
    public async Task Staff_mark_the_rest_paid_with_details_and_refund_it_after_cancelling()
    {
        await CreditAsync(_jdoe, 2m);
        var id = await BookingAsync(useWallet: true);

        var page = RenderPage<BookingDetailsPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='booking-payment-toggle']");
        var mark = ClickAsync(page, "Mark as paid");
        Dialogs!.WaitForElement("[data-testid='payment-details']");
        Assert.Contains("Records €3.00 as paid", Dialogs.Markup);
        await FillAsync(Dialogs, "Payment details", "Receipt 1042");
        await AnswerDialogAsync("Mark as paid");
        await mark;

        page.WaitForAssertion(() => Assert.Equal("€3.00 manual · Receipt 1042", page.Find("[data-testid='payment-manual']").TextContent.Trim()));
        Assert.Equal("€2.00 from wallet", page.Find("[data-testid='payment-wallet']").TextContent.Trim());

        var cancelled = await WithAsync<BookingService, BookingResult>(s => s.CancelAsync(AccessControlFixture.Principal(_admin), id));
        Assert.True(cancelled.Succeeded);
        Assert.Equal(2m, await BalanceAsync(_jdoe));

        page = RenderPage<BookingDetailsPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='refund-to-wallet']");
        var refund = ClickAsync(page, "Refund to wallet");
        await AnswerDialogAsync("Refund to wallet");
        await refund;

        await EventuallyAsync(async () => await BalanceAsync(_jdoe) == 5m);
        page.WaitForAssertion(() => Assert.Equal("€5.00 refunded to wallet", page.Find("[data-testid='payment-refunded']").TextContent.Trim()));
        Assert.Empty(page.FindAll("[data-testid='refund-to-wallet']"));
        Assert.Equal(0m, await DbAsync(db => db.Payments.Where(p => p.BookingId == id).OrderByDescending(p => p.Id).Select(p => p.ManualAmount ?? 0m).FirstAsync()));
    }

    [Fact]
    public async Task Booking_wizard_pays_from_the_wallet_when_the_switch_is_on()
    {
        await CreditAsync(_jdoe, 20m);
        await ActAsAsync(_jdoe);

        (int Id, bool ForOther)? saved = null;
        var start = Monday.AddDays(1).AddHours(13);
        var page = RenderPage<BookingWizard>(p => p
            .Add(x => x.PreselectResourceId, _laser)
            .Add(x => x.PreselectStart, start)
            .Add(x => x.PreselectEnd, start.AddHours(1))
            .Add(x => x.OnSaved, ((int Id, bool ForOther) result) => saved = result));
        page.WaitForElement("[data-testid='use-wallet']");
        await ChooseAsync(page, "Use wallet balance (€20.00)");
        page.WaitForAssertion(() => Assert.Equal("€5.00 from wallet", page.Find("[data-testid='wallet-split']").TextContent.Trim()));
        page.WaitForAssertion(() => Assert.False(page.FindAll("button").Single(b => b.TextContent.Trim() == "Book").HasAttribute("disabled")));
        await ClickAsync(page, "Book");

        page.WaitForAssertion(() => Assert.NotNull(saved));
        Assert.Equal(15m, await BalanceAsync(_jdoe));
        Assert.Equal(PaymentStatus.Paid, await DbAsync(db => db.Payments.Where(p => p.BookingId == saved!.Value.Id).OrderByDescending(p => p.Id)
            .Select(p => p.Status).FirstAsync()));
    }

    [Fact]
    public async Task Participant_pays_from_the_event_page_and_staff_refund_the_manual_rest_after_cancelling()
    {
        UseOnRendererSide<EventActions>();
        var from = Monday.AddDays(1).AddHours(13);
        var input = new EventInput("Workshop", null, from, from.AddHours(2), 8, 20m, _admin.Id, [], new EventRegistrationInput(true));
        var saved = await WithAsync<EventService, EventResult>(s => s.SaveAsync(AccessControlFixture.Principal(_admin), null, null, input, null));
        var ev = saved.Id!.Value;
        var registered = await WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.RegisterAsync(AccessControlFixture.Principal(_jdoe), ev, new Dictionary<string, string?>(), true));
        Assert.True(registered.Succeeded);
        await CreditAsync(_jdoe, 15m);

        await ActAsAsync(_jdoe);
        var page = RenderPage<EventPage>(p => p.Add(x => x.Id, ev));
        page.WaitForElement("[data-testid='pay-from-wallet']");
        await page.InvokeAsync(() => page.Find("button[data-testid='pay-from-wallet']").ClickAsync(new()));
        await EventuallyAsync(async () => await BalanceAsync(_jdoe) == 0m);
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[data-testid='pay-from-wallet']")));

        // The wallet is empty now: paying again reports the problem.
        var again = await WithAsync<EventRegistrationService, RegistrationResult>(s => s.PayFromWalletAsync(AccessControlFixture.Principal(_jdoe), ev));
        Assert.False(again.Succeeded);

        var id = await DbAsync(db => db.EventRegistrations.Where(r => r.EventId == ev).Select(r => r.Id).SingleAsync());
        Assert.True((await WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.SetPaidAsync(AccessControlFixture.Principal(_admin), id, true, details: "Card 7731"))).Succeeded);
        Assert.True((await WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.CancelOwnAsync(AccessControlFixture.Principal(_jdoe), ev))).Succeeded);
        Assert.Equal(15m, await BalanceAsync(_jdoe));

        await ActAsAsync(_admin);
        page = RenderPage<EventPage>(p => p.Add(x => x.Id, ev));
        page.WaitForElement("[data-testid='participants']");
        var showCancelled = page.FindAll("label.mud-switch").Single(l => l.TextContent.Contains("Show cancelled")).QuerySelector("input")!;
        await page.InvokeAsync(() => showCancelled.ChangeAsync(new() { Value = true }));
        page.WaitForElement("[data-testid='refund-to-wallet']");
        var refund = page.InvokeAsync(() => page.Find("[data-testid='refund-to-wallet']").ClickAsync(new()));
        await AnswerDialogAsync("Refund to wallet");
        await refund;

        await EventuallyAsync(async () => await BalanceAsync(_jdoe) == 20m);
    }
}
