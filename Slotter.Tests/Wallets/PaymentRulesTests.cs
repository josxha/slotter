using Slotter.Payments;
using Slotter.Wallets;

namespace Slotter.Tests.Wallets;

public sealed class PaymentRulesTests
{
    [Fact]
    public void Wallet_and_manual_payments_cover_the_total()
    {
        Assert.Equal(new PaymentState(PaymentStatus.Paid, 12m, 0m, 0m), PaymentRules.State(12m, 12m, null));
        Assert.Equal(new PaymentState(PaymentStatus.NotPaid, 8m, 0m, 4m), PaymentRules.State(12m, 8m, null));
        Assert.Equal(new PaymentState(PaymentStatus.Paid, 8m, 4m, 0m), PaymentRules.State(12m, 8m, new Payment { Status = PaymentStatus.Paid, ManualAmount = 4m }));
        Assert.Equal(new PaymentState(PaymentStatus.NotPaid, 0m, 0m, 0m), PaymentRules.State(0m, 0m, null));
    }

    [Fact]
    public void Entries_before_wallets_cover_all_or_nothing()
    {
        Assert.Equal(12m, PaymentRules.Manual(new Payment { Status = PaymentStatus.Paid }, 12m, 0m));
        Assert.Equal(4m, PaymentRules.Manual(new Payment { Status = PaymentStatus.Paid }, 12m, 8m));
        Assert.Equal(0m, PaymentRules.Manual(new Payment { Status = PaymentStatus.NotPaid }, 12m, 0m));
        Assert.Equal(0m, PaymentRules.Manual(null, 12m, 0m));
    }

    [Fact]
    public void Budget_charge_pays_everything()
    {
        Assert.Equal(new PaymentState(PaymentStatus.Paid, 0m, 0m, 0m, 3), PaymentRules.State(12m, 5m, new Payment { Status = PaymentStatus.Paid, BudgetId = 3 }));
        Assert.Equal(0m, PaymentRules.Manual(new Payment { Status = PaymentStatus.Paid, BudgetId = 3 }, 12m, 0m));
    }

    [Theory]
    [InlineData(6, 12, 0, 6, 0)]
    [InlineData(6, 4, 8, 4, 2)]
    [InlineData(20, 12, 0, 0, 0)]
    [InlineData(0, 0, 12, 0, 12)]
    public void Excess_comes_from_the_wallet_first(decimal total, decimal wallet, decimal manual, decimal fromWallet, decimal fromManual) =>
        Assert.Equal((fromWallet, fromManual), PaymentRules.Excess(total, wallet, manual));

    [Fact]
    public void Wallet_rules()
    {
        Assert.Equal(-5m, WalletRules.Signed(WalletTransactionKind.Payment, 5m));
        Assert.Equal(-5m, WalletRules.Signed(WalletTransactionKind.Debit, 5m));
        Assert.Equal(5m, WalletRules.Signed(WalletTransactionKind.Refund, 5m));
        Assert.Equal(5m, WalletRules.Signed(WalletTransactionKind.Credit, 5m));
        Assert.Equal(8m, WalletRules.PayAmount(8m, 12m));
        Assert.Equal(12m, WalletRules.PayAmount(20m, 12m));
        Assert.Equal(0m, WalletRules.PayAmount(-1m, 12m));
        Assert.True(WalletRules.IsValidAmount(0.01m));
        Assert.False(WalletRules.IsValidAmount(0.001m));
        Assert.False(WalletRules.IsValidAmount(0m));
        Assert.Null(WalletRules.CleanReason("  "));
        Assert.Equal("Top-up", WalletRules.CleanReason(" Top-up "));
    }
}
