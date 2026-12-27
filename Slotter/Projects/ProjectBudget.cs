namespace Slotter.Projects;

/// <summary>Why a project cannot take a charge.</summary>
public enum ProjectChargeProblem
{
    /// <summary>The user is neither owner nor member, the period has ended or the start lies outside it.</summary>
    NotAvailable,

    /// <summary>The remaining budget after the charge would be below 0 and the project may not be overdrawn.</summary>
    BudgetExceeded,
}

/// <summary>The budget figures of a project. <see cref="Used"/>: charges; <see cref="Reserved"/>: waiting-list reservations.</summary>
/// <param name="Income">Paid fees of registered participants of events on the project.</param>
public sealed record ProjectBalance(decimal Budget, decimal Used, decimal Reserved, decimal Income = 0m)
{
    public decimal Remaining => Budget + Income - Used - Reserved;
}

/// <summary>
/// The days a booking or event covers: the day of its start and the day of its last moment (end minus one tick), so an end at midnight
/// does not count the next day.
/// </summary>
public readonly record struct ProjectSpan(DateOnly FirstDay, DateOnly LastDay)
{
    public static ProjectSpan Of(DateTime start, DateTime end) =>
        new(DateOnly.FromDateTime(start), DateOnly.FromDateTime(end > start ? end.AddTicks(-1) : start));

    /// <summary>Whether the span lies within the project's period.</summary>
    public bool Within(Project project) => FirstDay >= project.FirstDay && LastDay <= project.LastDay;
}

/// <summary>Rules for charging a project (see spec projects). Free of EF Core so they can be unit-tested.</summary>
public static class ProjectBudget
{
    /// <summary>Owners and members may charge.</summary>
    public static bool MayCharge(Project project, string userId) =>
        project.OwnerId == userId || project.Members.Any(m => m.UserId == userId);

    /// <summary>
    /// Whether <paramref name="userId"/> may charge <paramref name="project"/> for something covering <paramref name="span"/>:
    /// owner or member, the period has not ended on <paramref name="today"/> and contains the span.
    /// </summary>
    public static bool IsAvailable(Project project, string userId, ProjectSpan span, DateOnly today) =>
        MayCharge(project, userId) && project.LastDay >= today && span.Within(project);

    /// <summary>Whether a charge of <paramref name="amount"/> fits; <paramref name="balance"/> without the charge itself.</summary>
    public static bool Fits(Project project, ProjectBalance balance, decimal amount) =>
        project.MayOverdraw || balance.Remaining - amount >= 0;

    /// <summary>The problem of charging <paramref name="amount"/>, or null if the charge is allowed.</summary>
    public static ProjectChargeProblem? Check(Project project, ProjectBalance balance, string userId, ProjectSpan span, DateOnly today,
        decimal amount)
    {
        if (!IsAvailable(project, userId, span, today))
        {
            return ProjectChargeProblem.NotAvailable;
        }

        return Fits(project, balance, amount) ? null : ProjectChargeProblem.BudgetExceeded;
    }

    /// <summary>
    /// The problem of keeping <paramref name="project"/> on a changed booking or event: membership and an ended period no longer count,
    /// but the span must still lie in the period. The budget counts only when the amount grew beyond <paramref name="keptAmount"/>.
    /// </summary>
    public static ProjectChargeProblem? CheckKept(Project project, ProjectBalance balance, ProjectSpan span, decimal amount, decimal keptAmount)
    {
        if (!span.Within(project))
        {
            return ProjectChargeProblem.NotAvailable;
        }

        return Fits(project, balance, amount) || amount <= keptAmount ? null : ProjectChargeProblem.BudgetExceeded;
    }

    /// <summary>The purpose cleaned of surrounding white space; null if empty.</summary>
    public static string? CleanPurpose(string? purpose) => string.IsNullOrWhiteSpace(purpose) ? null : purpose.Trim();
}
