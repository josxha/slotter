namespace Slotter.Budgets;

/// <summary>Why a budget cannot take a charge.</summary>
public enum BudgetChargeProblem
{
    /// <summary>The user is neither owner nor member, the period has ended or the start lies outside it.</summary>
    NotAvailable,

    /// <summary>The remaining amount after the charge would be below 0 and the budget may not be overdrawn.</summary>
    BudgetExceeded,
}

/// <summary>The budget figures of a budget. <see cref="Used"/>: charges; <see cref="Reserved"/>: waiting-list reservations.</summary>
/// <param name="Income">Paid fees of registered participants of events on the budget.</param>
public sealed record BudgetBalance(decimal Amount, decimal Used, decimal Reserved, decimal Income = 0m)
{
    public decimal Remaining => Amount + Income - Used - Reserved;
}

/// <summary>
/// The days a booking or event covers: the day of its start and the day of its last moment (end minus one tick), so an end at midnight
/// does not count the next day.
/// </summary>
public readonly record struct BudgetSpan(DateOnly FirstDay, DateOnly LastDay)
{
    public static BudgetSpan Of(DateTime start, DateTime end) =>
        new(DateOnly.FromDateTime(start), DateOnly.FromDateTime(end > start ? end.AddTicks(-1) : start));

    /// <summary>Whether the span lies within the budget's period.</summary>
    public bool Within(Budget budget) => FirstDay >= budget.FirstDay && LastDay <= budget.LastDay;
}

/// <summary>Rules for charging a budget (see spec budgets). Free of EF Core so they can be unit-tested.</summary>
public static class BudgetRules
{
    /// <summary>Owners and members may charge.</summary>
    public static bool MayCharge(Budget budget, string userId) =>
        budget.OwnerId == userId || budget.Members.Any(m => m.UserId == userId);

    /// <summary>
    /// Whether <paramref name="userId"/> may charge <paramref name="budget"/> for something covering <paramref name="span"/>:
    /// owner or member, the period has not ended on <paramref name="today"/> and contains the span.
    /// </summary>
    public static bool IsAvailable(Budget budget, string userId, BudgetSpan span, DateOnly today) =>
        MayCharge(budget, userId) && budget.LastDay >= today && span.Within(budget);

    /// <summary>Whether a charge of <paramref name="amount"/> fits; <paramref name="balance"/> without the charge itself.</summary>
    public static bool Fits(Budget budget, BudgetBalance balance, decimal amount) =>
        budget.MayOverdraw || balance.Remaining - amount >= 0;

    /// <summary>The problem of charging <paramref name="amount"/>, or null if the charge is allowed.</summary>
    public static BudgetChargeProblem? Check(Budget budget, BudgetBalance balance, string userId, BudgetSpan span, DateOnly today,
        decimal amount)
    {
        if (!IsAvailable(budget, userId, span, today))
        {
            return BudgetChargeProblem.NotAvailable;
        }

        return Fits(budget, balance, amount) ? null : BudgetChargeProblem.BudgetExceeded;
    }

    /// <summary>
    /// The problem of keeping <paramref name="budget"/> on a changed booking or event: membership and an ended period no longer count,
    /// but the span must still lie in the period. The budget counts only when the amount grew beyond <paramref name="keptAmount"/>.
    /// </summary>
    public static BudgetChargeProblem? CheckKept(Budget budget, BudgetBalance balance, BudgetSpan span, decimal amount, decimal keptAmount)
    {
        if (!span.Within(budget))
        {
            return BudgetChargeProblem.NotAvailable;
        }

        return Fits(budget, balance, amount) || amount <= keptAmount ? null : BudgetChargeProblem.BudgetExceeded;
    }

    /// <summary>The purpose cleaned of surrounding white space; null if empty.</summary>
    public static string? CleanPurpose(string? purpose) => string.IsNullOrWhiteSpace(purpose) ? null : purpose.Trim();
}
