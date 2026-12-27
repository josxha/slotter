namespace Slotter.Budgets;

/// <summary>
/// A budget that bookings and event registrations can be charged to. Charges are not stored here: a booking or registration with
/// <c>BudgetId</c> set is charged (or, while waiting, reserved); see <see cref="BudgetRules"/>.
/// </summary>
public class Budget
{
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 2000;
    public const int PurposeMaxLength = 200;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    public string? Description { get; set; }

    /// <summary>The user who controls the budget. Null after that account was deleted.</summary>
    public string? OwnerId { get; set; }

    /// <summary>Null after that account was deleted.</summary>
    public string? CreatedById { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    public decimal Amount { get; set; }

    public DateOnly FirstDay { get; set; }

    /// <summary>Inclusive.</summary>
    public DateOnly LastDay { get; set; }

    /// <summary>No lower limit for the remaining amount.</summary>
    public bool MayOverdraw { get; set; }

    /// <summary>Whether a charge asks for a purpose.</summary>
    public BudgetPurposeMode PurposeMode { get; set; } = BudgetPurposeMode.Required;

    public List<BudgetMember> Members { get; set; } = [];
}

/// <summary>Whether a charge to a budget asks for a purpose (spec budgets, "Purpose of a charge").</summary>
public enum BudgetPurposeMode
{
    Required,
    Optional,
    None,
}

/// <summary>A user who may charge the budget.</summary>
public class BudgetMember
{
    public int BudgetId { get; set; }

    public string UserId { get; set; } = "";
}

public enum BudgetChangeKind
{
    Created,
    Changed,
}

/// <summary>One entry of a budget's history; <see cref="Fields"/> holds old and new lines per changed field (see <see cref="BudgetHistory"/>).</summary>
public class BudgetChange
{
    public int Id { get; set; }

    public int BudgetId { get; set; }

    /// <summary>UTC.</summary>
    public DateTime At { get; set; }

    /// <summary>Null after that account was deleted.</summary>
    public string? ActorId { get; set; }

    public BudgetChangeKind Kind { get; set; }

    public List<BudgetFieldChange> Fields { get; set; } = [];
}

/// <param name="Field">One of <see cref="BudgetHistory.Fields"/>.</param>
public sealed record BudgetFieldChange(string Field, IReadOnlyList<string> Before, IReadOnlyList<string> After);
