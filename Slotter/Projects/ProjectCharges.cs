using Microsoft.EntityFrameworkCore;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Events;

namespace Slotter.Projects;

/// <summary>
/// Budget queries shared by the booking, registration and project services. Charges are derived: bookings with a project that are not
/// cancelled, registered registrations with a project; reservations: waiting-list entries with a project.
/// </summary>
public static class ProjectCharges
{
    /// <summary>
    /// Balances of <paramref name="projectIds"/> (all projects if null). <paramref name="excludeBookingId"/> and
    /// <paramref name="excludeRegistrationId"/> leave out the item being changed.
    /// </summary>
    public static async Task<Dictionary<int, ProjectBalance>> BalancesAsync(ApplicationDbContext db, IReadOnlyCollection<int>? projectIds,
        CancellationToken ct, int? excludeBookingId = null, int? excludeRegistrationId = null, int? excludeEventId = null)
    {
        var projects = db.Projects.AsNoTracking();
        if (projectIds is not null)
        {
            projects = projects.Where(p => projectIds.Contains(p.Id));
        }

        var budgets = await projects.Select(p => new { p.Id, p.Budget }).ToDictionaryAsync(p => p.Id, p => p.Budget, ct);
        var ids = budgets.Keys.ToList();
        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.ProjectId != null && ids.Contains(b.ProjectId.Value) && b.CancelledAt == null && b.Id != excludeBookingId
                        && (excludeEventId == null || b.EventId != excludeEventId))
            .Select(b => new { ProjectId = b.ProjectId!.Value, b.PricePerHour, b.PricePerDay, b.Start, b.End })
            .ToListAsync(ct);
        var registrations = await db.EventRegistrations.AsNoTracking()
            .Where(r => r.ProjectId != null && ids.Contains(r.ProjectId.Value) && r.Id != excludeRegistrationId
                        && (r.Status == EventRegistrationStatus.Registered || r.Status == EventRegistrationStatus.Waiting))
            .Select(r => new { ProjectId = r.ProjectId!.Value, r.Fee, r.Status })
            .ToListAsync(ct);
        var income = await IncomeAsync(db, ids, ct);
        return budgets.ToDictionary(p => p.Key, p => new ProjectBalance(p.Value,
            bookings.Where(b => b.ProjectId == p.Key).Sum(b => BookingPrice.For(b.PricePerHour, b.PricePerDay, b.Start, b.End))
            + registrations.Where(r => r.ProjectId == p.Key && r.Status == EventRegistrationStatus.Registered).Sum(r => r.Fee ?? 0m),
            registrations.Where(r => r.ProjectId == p.Key && r.Status == EventRegistrationStatus.Waiting).Sum(r => r.Fee ?? 0m),
            income.GetValueOrDefault(p.Key)));
    }

    /// <summary>Registered registrations of events on <paramref name="projectIds"/> whose latest payment is paid, with the event's project.</summary>
    public static async Task<List<(int ProjectId, EventRegistration Registration)>> IncomeRegistrationsAsync(ApplicationDbContext db,
        IReadOnlyCollection<int> projectIds, CancellationToken ct)
    {
        var registrations = await db.EventRegistrations.AsNoTracking().Include(r => r.Event)
            .Where(r => r.Event!.ProjectId != null && projectIds.Contains(r.Event.ProjectId.Value) && r.Status == EventRegistrationStatus.Registered
                        && r.Fee > 0)
            .ToListAsync(ct);
        var paid = await Slotter.Payments.PaymentQueries.PaidRegistrationsAsync(db, registrations.Select(r => r.Id).ToList(), ct);
        return registrations.Where(r => paid.ContainsKey(r.Id)).Select(r => (r.Event!.ProjectId!.Value, r)).ToList();
    }

    private static async Task<Dictionary<int, decimal>> IncomeAsync(ApplicationDbContext db, IReadOnlyCollection<int> projectIds, CancellationToken ct) =>
        (await IncomeRegistrationsAsync(db, projectIds, ct)).GroupBy(x => x.ProjectId).ToDictionary(g => g.Key, g => g.Sum(x => x.Registration.Fee ?? 0m));

    /// <summary>
    /// Checks a charge of <paramref name="amount"/> to project <paramref name="projectId"/> for <paramref name="userId"/> inside the caller's
    /// transaction. Returns the project (null if it does not exist, reported as not available), its balance without the charge, and the problem.
    /// </summary>
    public static async Task<(Project? Project, ProjectBalance? Balance, ProjectChargeProblem? Problem)> CheckAsync(ApplicationDbContext db,
        int projectId, string userId, DateOnly startDay, DateOnly today, decimal amount, CancellationToken ct,
        int? excludeBookingId = null, int? excludeRegistrationId = null, int? excludeEventId = null)
    {
        var project = await db.Projects.AsNoTracking().Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (project is null)
        {
            return (null, null, ProjectChargeProblem.NotAvailable);
        }

        var balance = (await BalancesAsync(db, [projectId], ct, excludeBookingId, excludeRegistrationId, excludeEventId))[projectId];
        return (project, balance, ProjectBudget.Check(project, balance, userId, startDay, today, amount));
    }

    /// <summary>
    /// Projects <paramref name="userId"/> owns or is a member of whose period has not ended on <paramref name="today"/> and contains
    /// <paramref name="startDay"/>, by name, with their balances.
    /// </summary>
    public static async Task<List<(Project Project, ProjectBalance Balance)>> AvailableAsync(ApplicationDbContext db, string userId,
        DateOnly startDay, DateOnly today, CancellationToken ct, int? excludeBookingId = null)
    {
        var projects = await db.Projects.AsNoTracking().Include(p => p.Members)
            .Where(p => (p.OwnerId == userId || p.Members.Any(m => m.UserId == userId))
                        && p.LastDay >= today && p.FirstDay <= startDay && p.LastDay >= startDay)
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .ToListAsync(ct);
        var balances = await BalancesAsync(db, projects.Select(p => p.Id).ToList(), ct, excludeBookingId);
        return projects.Select(p => (p, balances[p.Id])).ToList();
    }

    /// <summary>Names of <paramref name="ids"/>.</summary>
    public static async Task<Dictionary<int, string>> NamesAsync(ApplicationDbContext db, IEnumerable<int?> ids, CancellationToken ct)
    {
        var list = ids.OfType<int>().Distinct().ToList();
        return list.Count == 0 ? [] : await db.Projects.AsNoTracking().Where(p => list.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, ct);
    }
}
