using Slotter.Budgets;

namespace Slotter.Tests.Budgets;

public sealed class BudgetRulesTests
{
    private static readonly DateOnly Today = new(2027, 1, 4);

    private static BudgetSpan Day(DateOnly day) => new(day, day);

    private static Budget Budget(bool mayOverdraw = false) => new()
    {
        Name = "Drone prototype", OwnerId = "owner", Amount = 100m, FirstDay = new DateOnly(2027, 1, 1), LastDay = new DateOnly(2027, 6, 30),
        MayOverdraw = mayOverdraw, Members = [new BudgetMember { UserId = "member" }],
    };

    [Theory]
    [InlineData("owner", true)]
    [InlineData("member", true)]
    [InlineData("other", false)]
    public void Owner_and_members_may_charge(string userId, bool expected) =>
        Assert.Equal(expected, BudgetRules.IsAvailable(Budget(), userId, Day(Today), Today));

    [Fact]
    public void Span_must_lie_within_the_period_that_has_not_ended()
    {
        var budget = Budget();
        Assert.False(BudgetRules.IsAvailable(budget, "member", Day(new DateOnly(2027, 7, 1)), Today));
        Assert.False(BudgetRules.IsAvailable(budget, "member", Day(new DateOnly(2026, 12, 31)), Today));
        Assert.False(BudgetRules.IsAvailable(budget, "member", Day(new DateOnly(2027, 6, 30)), new DateOnly(2027, 7, 1)));
        Assert.True(BudgetRules.IsAvailable(budget, "member", Day(new DateOnly(2027, 6, 30)), Today));
        var pastTheEnd = BudgetSpan.Of(new DateTime(2027, 6, 30, 20, 0, 0), new DateTime(2027, 7, 1, 8, 0, 0));
        Assert.False(BudgetRules.IsAvailable(budget, "member", pastTheEnd, Today));
        Assert.Equal(BudgetChargeProblem.NotAvailable, BudgetRules.CheckKept(budget, new BudgetBalance(100m, 0m, 0m), pastTheEnd, 1m, 1m));
    }

    [Fact]
    public void Span_ending_at_midnight_covers_only_the_days_before()
    {
        Assert.Equal(new BudgetSpan(new DateOnly(2027, 6, 30), new DateOnly(2027, 6, 30)),
            BudgetSpan.Of(new DateTime(2027, 6, 30, 20, 0, 0), new DateTime(2027, 7, 1)));
        Assert.Equal(new BudgetSpan(new DateOnly(2027, 6, 30), new DateOnly(2027, 6, 30)),
            BudgetSpan.Of(new DateTime(2027, 6, 30, 20, 0, 0), new DateTime(2027, 6, 30, 20, 0, 0)));
        Assert.True(BudgetSpan.Of(new DateTime(2027, 6, 30, 20, 0, 0), new DateTime(2027, 7, 1)).Within(Budget()));
    }

    [Fact]
    public void Remaining_budget_counts_income_used_and_reserved() =>
        Assert.Equal(430m, new BudgetBalance(500m, 100m, 0m, 30m).Remaining);

    [Fact]
    public void Budget_limit_unless_overdrawn()
    {
        var balance = new BudgetBalance(100m, 90m, 0m);
        Assert.Equal(BudgetChargeProblem.BudgetExceeded, BudgetRules.Check(Budget(), balance, "member", Day(Today), Today, 12m));
        Assert.Null(BudgetRules.Check(Budget(), balance, "member", Day(Today), Today, 10m));
        Assert.Null(BudgetRules.Check(Budget(mayOverdraw: true), balance, "member", Day(Today), Today, 12m));
        Assert.Equal(BudgetChargeProblem.NotAvailable, BudgetRules.Check(Budget(), balance, "other", Day(Today), Today, 1m));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData(" Print prototype ", "Print prototype")]
    public void Purpose_is_trimmed(string? input, string? expected) => Assert.Equal(expected, BudgetRules.CleanPurpose(input));
}
