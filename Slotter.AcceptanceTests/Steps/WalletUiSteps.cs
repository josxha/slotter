using System.Globalization;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Configuration;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Wallet pages in the browser. Wallets are arranged through <see cref="Slotter.Wallets.WalletService"/> and <see cref="BookingService"/>:
/// a payment books "Laser cutter" (12.00 per hour) for one hour from Monday 12:00 with the wallet.
/// </summary>
[Binding]
[Scope(Feature = "wallets-ui")]
public sealed class WalletUiSteps(SlotterDriver driver, NavigationSteps navigation)
{
    private const string Laser = "Laser cutter";

    private static decimal Amount(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    private static string Money(decimal amount) => CurrencyFormat.Format(amount, "EUR");

    [Given(@"^""(\w+)"" holds no permission and the wallet of ""\1"" has no transactions$")]
    public Task NoTransactions(string userName) => driver.EnsureUserAsync(userName);

    [Given(@"^""(\w+)"" holds no permission and the wallet of ""\1"" has a refund$")]
    public async Task WithRefund(string userName)
    {
        await driver.EnsureUserAsync(userName);
        await driver.CreditWalletAsync(userName, 12m);
        var id = await PayBookingAsync(userName);
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.CancelAsync(admin, id));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Given(@"^the wallet of ""(\w+)"" has a credit of (\d+\.\d\d) and a payment of 12\.00$")]
    public async Task CreditAndPayment(string userName, string credit)
    {
        await driver.EnsureUserAsync(userName);
        await driver.CreditWalletAsync(userName, Amount(credit));
        await PayBookingAsync(userName);
    }

    [Then(@"^the page shows balance (\d+\.\d\d) and both transactions$")]
    public async Task BalanceAndBoth(string balance)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("wallet-balance")).ToHaveTextAsync(driver.Text("Wallet_Balance", Money(Amount(balance))));
        await Expect(page.GetByTestId("wallet-kind")).ToHaveTextAsync([driver.Text("Wallet_Kind_Payment"), driver.Text("Wallet_Kind_Credit")]);
    }

    [Given(@"^""(\w+)"" holds ""Manage wallets"" and the wallet of ""(\w+)"" has balance 0\.00$")]
    public async Task StaffAndEmptyWallet(string staff, string userName)
    {
        await driver.EnsureUserAsync(staff, Permissions.ManageWallets);
        await driver.EnsureUserAsync(userName);
    }

    [When(@"^""(\w+)"" opens the wallet page of ""(\w+)""$")]
    public async Task OpensWalletPage(string viewer, string userName)
    {
        await driver.EnsureUserAsync(userName);
        await navigation.UserOpens(viewer, $"/wallets/{driver.User(userName).Id}");
    }

    [When(@"^""(\w+)"" selects ""Credit"", enters (\d+\.\d\d) and reason ""([^""]+)"" and saves$")]
    public async Task Credits(string _, string amount, string reason)
    {
        var page = await driver.PageAsync();
        await page.GetByTestId("wallet-credit").ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await SlotterDriver.FillAsync(dialog.GetByLabel(driver.Text("Wallet_Field_Amount")), amount);
        await SlotterDriver.FillAsync(dialog.GetByLabel(driver.Text("Wallet_Field_Reason")), reason);
        await dialog.GetByTestId("wallet-save").ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [Then(@"^the page shows balance (\d+\.\d\d) and the transaction ""([^""]+)""$")]
    public async Task BalanceAndTransaction(string balance, string reason)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("wallet-balance")).ToHaveTextAsync(driver.Text("Wallet_Balance", Money(Amount(balance))));
        await Expect(page.GetByTestId("wallet-reason")).ToHaveTextAsync([reason]);
    }

    private async Task<int> PayBookingAsync(string userName)
    {
        if (!driver.ResourceNames.Contains(Laser))
        {
            await driver.CreateResourceAsync(Laser, configure: r =>
            {
                r.Price = 12m;
                r.PriceUnit = PriceUnit.Hour;
            });
        }

        var start = driver.Day(0, 12);
        var request = new BookingRequest(driver.User(userName).Id, start, start.AddHours(1), driver.Resource(Laser), [], null, UseWallet: true);
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(admin, request));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }
}
