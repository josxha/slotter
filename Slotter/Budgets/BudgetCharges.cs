using Microsoft.EntityFrameworkCore;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Events;

namespace Slotter.Budgets;

/// <summary>
/// Queries shared by the booking, registration and budget services. Charges are derived: bookings with a budget that are not
/// cancelled, registered registrations with a budget; reservations: waiting-list entries with a budget.
/// </summary>
public static class BudgetCharges
{
    /// <summary>
    /// Balances of <paramref name="budgetIds"/> (all budgets if null). <paramref name="excludeBookingId"/> and
    /// <paramref name="excludeRegistrationId"/> leave out the item being changed.
    /// </summary>
    public static async Task<Dictionary<int, BudgetBalance>> BalancesAsync(ApplicationDbContext db, IReadOnlyCollection<int>? budgetIds,
        CancellationToken ct, int? excludeBookingId = null, int? excludeRegistrationId = null, int? excludeEventId = null)
    {
        var budgets = db.Budgets.AsNoTracking();
        if (budgetIds is not null)
        {
            budgets = budgets.Where(p => budgetIds.Contains(p.Id));
        }

        var amounts = await budgets.Select(p => new { p.Id, p.Amount }).ToDictionaryAsync(p => p.Id, p => p.Amount, ct);
        var ids = amounts.Keys.ToList();
        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.BudgetId != null && ids.Contains(b.BudgetId.Value) && b.CancelledAt == null && b.Id != excludeBookingId
                        && (excludeEventId == null || b.EventId != excludeEventId))
            .Select(b => new { BudgetId = b.BudgetId!.Value, b.PricePerHour, b.PricePerDay, b.Start, b.End })
            .ToListAsync(ct);
        var registrations = await db.EventRegistrations.AsNoTracking()
            .Where(r => r.BudgetId != null && ids.Contains(r.BudgetId.Value) && r.Id != excludeRegistrationId
                        && (r.Status == EventRegistrationStatus.Registered || r.Status == EventRegistrationStatus.Waiting))
            .Select(r => new { BudgetId = r.BudgetId!.Value, r.Fee, r.Status })
            .ToListAsync(ct);
        var income = await IncomeAsync(db, ids, ct);
        var used = bookings.GroupBy(b => b.BudgetId).ToDictionary(g => g.Key, g => g.Sum(b => BookingPrice.For(b.PricePerHour, b.PricePerDay, b.Start, b.End)));
        var fees = registrations.ToLookup(r => (r.BudgetId, r.Status), r => r.Fee ?? 0m);
        return amounts.ToDictionary(p => p.Key, p => new BudgetBalance(p.Value,
            used.GetValueOrDefault(p.Key) + fees[(p.Key, EventRegistrationStatus.Registered)].Sum(),
            fees[(p.Key, EventRegistrationStatus.Waiting)].Sum(),
            income.GetValueOrDefault(p.Key)));
    }

    /// <summary>Registered registrations of events on <paramref name="budgetIds"/> whose latest payment is paid, with the event's budget.</summary>
    public static async Task<List<(int BudgetId, EventRegistration Registration)>> IncomeRegistrationsAsync(ApplicationDbContext db,
        IReadOnlyCollection<int> budgetIds, CancellationToken ct)
    {
        var registrations = await db.EventRegistrations.AsNoTracking().Include(r => r.Event)
            .Where(r => r.Event!.BudgetId != null && budgetIds.Contains(r.Event.BudgetId.Value) && r.Status == EventRegistrationStatus.Registered
                        && r.Fee > 0)
            .ToListAsync(ct);
        var paid = await Slotter.Payments.PaymentQueries.PaidRegistrationsAsync(db, registrations.Select(r => r.Id).ToList(), ct);
        return registrations.Where(r => paid.ContainsKey(r.Id)).Select(r => (r.Event!.BudgetId!.Value, r)).ToList();
    }

    private static async Task<Dictionary<int, decimal>> IncomeAsync(ApplicationDbContext db, IReadOnlyCollection<int> budgetIds, CancellationToken ct) =>
        (await IncomeRegistrationsAsync(db, budgetIds, ct)).GroupBy(x => x.BudgetId).ToDictionary(g => g.Key, g => g.Sum(x => x.Registration.Fee ?? 0m));

    /// <summary>
    /// Checks a charge of <paramref name="amount"/> to budget <paramref name="budgetId"/> for <paramref name="userId"/> inside the caller's
    /// transaction. Returns the budget (null if it does not exist, reported as not available), its balance without the charge, and the problem.
    /// </summary>
    public static async Task<(Budget? Budget, BudgetBalance? Balance, BudgetChargeProblem? Problem)> CheckAsync(ApplicationDbContext db,
        int budgetId, string userId, BudgetSpan span, DateOnly today, decimal amount, CancellationToken ct,
        int? excludeBookingId = null, int? excludeRegistrationId = null, int? excludeEventId = null, decimal? keptAmount = null)
    {
        var budget = await db.Budgets.AsNoTracking().Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == budgetId, ct);
        if (budget is null)
        {
            return (null, null, BudgetChargeProblem.NotAvailable);
        }

        var balance = (await BalancesAsync(db, [budgetId], ct, excludeBookingId, excludeRegistrationId, excludeEventId))[budgetId];
        return (budget, balance, keptAmount is { } kept
            ? BudgetRules.CheckKept(budget, balance, span, amount, kept)
            : BudgetRules.Check(budget, balance, userId, span, today, amount));
    }

    /// <summary>
    /// Problems of a charge of <paramref name="amount"/> to <paramref name="budgetId"/>, as booking problems at the budget and purpose
    /// fields: the purpose as the budget's <see cref="Budget.PurposeMode"/> asks and an amount above 0 (both only for a charge
    /// <paramref name="withPurpose"/>, not for event bookings), availability and
    /// budget. <paramref name="keptAmount"/>: the budget is kept on a change that charged this amount before (see
    /// <see cref="BudgetRules.CheckKept"/>). Parameters <paramref name="excludeBookingId"/> etc. as in <see cref="BalancesAsync"/>.
    /// </summary>
    public static async Task<List<BookingProblem>> ProblemsAsync(ApplicationDbContext db, int budgetId, string? purpose, bool withPurpose,
        string userId, DateTime start, DateTime end, DateOnly today, decimal amount, CancellationToken ct, decimal? keptAmount = null,
        int? excludeBookingId = null, int? excludeRegistrationId = null, int? excludeEventId = null)
    {
        var problems = new List<BookingProblem>();
        if (withPurpose)
        {
            var mode = await PurposeModeAsync(db, budgetId, ct);
            var cleaned = mode == BudgetPurposeMode.None ? null : BudgetRules.CleanPurpose(purpose);
            if (cleaned is null && mode == BudgetPurposeMode.Required)
            {
                problems.Add(new BookingProblem(BookingProblemCode.PurposeRequired, Field: BookingFields.BudgetPurpose));
            }
            else if (cleaned?.Length > Budget.PurposeMaxLength)
            {
                problems.Add(new BookingProblem(BookingProblemCode.PurposeTooLong, Field: BookingFields.BudgetPurpose));
            }

            if (amount <= 0)
            {
                problems.Add(new BookingProblem(BookingProblemCode.NotChargeable, Field: BookingFields.Budget));
                return problems;
            }
        }

        var (budget, balance, problem) = await CheckAsync(db, budgetId, userId, BudgetSpan.Of(start, end), today, amount, ct,
            excludeBookingId, excludeRegistrationId, excludeEventId, keptAmount);
        switch (problem)
        {
            case BudgetChargeProblem.NotAvailable:
                problems.Add(new BookingProblem(BookingProblemCode.BudgetNotAvailable, Field: BookingFields.Budget, Reason: budget?.Name ?? ""));
                break;
            case BudgetChargeProblem.BudgetExceeded:
                problems.Add(new BookingProblem(BookingProblemCode.BudgetExceeded, Field: BookingFields.Budget, Reason: budget!.Name,
                    Amount: balance!.Remaining));
                break;
        }

        return problems;
    }

    /// <summary>The purpose to store for a charge to <paramref name="budgetId"/>: none without a budget or with purpose setting "none".</summary>
    public static async Task<string?> StoredPurposeAsync(ApplicationDbContext db, int? budgetId, string? purpose, CancellationToken ct) =>
        budgetId is { } id && await PurposeModeAsync(db, id, ct) != BudgetPurposeMode.None ? BudgetRules.CleanPurpose(purpose) : null;

    private static Task<BudgetPurposeMode> PurposeModeAsync(ApplicationDbContext db, int budgetId, CancellationToken ct) =>
        db.Budgets.AsNoTracking().Where(p => p.Id == budgetId).Select(p => p.PurposeMode).FirstOrDefaultAsync(ct);

    /// <summary>
    /// Budgets <paramref name="userId"/> owns or is a member of whose period has not ended on <paramref name="today"/> and contains
    /// <paramref name="span"/>, by name, with their balances.
    /// </summary>
    public static async Task<List<(Budget Budget, BudgetBalance Balance)>> AvailableAsync(ApplicationDbContext db, string userId,
        BudgetSpan span, DateOnly today, CancellationToken ct, int? excludeBookingId = null)
    {
        var budgets = await db.Budgets.AsNoTracking().Include(p => p.Members)
            .Where(p => (p.OwnerId == userId || p.Members.Any(m => m.UserId == userId))
                        && p.LastDay >= today && p.FirstDay <= span.FirstDay && p.LastDay >= span.LastDay)
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .ToListAsync(ct);
        var balances = await BalancesAsync(db, budgets.Select(p => p.Id).ToList(), ct, excludeBookingId);
        return budgets.Select(p => (p, balances[p.Id])).ToList();
    }

    /// <summary>Names of <paramref name="ids"/>.</summary>
    public static async Task<Dictionary<int, string>> NamesAsync(ApplicationDbContext db, IEnumerable<int?> ids, CancellationToken ct)
    {
        var list = ids.OfType<int>().Distinct().ToList();
        return list.Count == 0 ? [] : await db.Budgets.AsNoTracking().Where(p => list.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, ct);
    }
}
