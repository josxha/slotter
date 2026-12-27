namespace Slotter.Projects;

/// <summary>
/// A budget that bookings and event registrations can be charged to. Charges are not stored here: a booking or registration with
/// <c>ProjectId</c> set is charged (or, while waiting, reserved); see <see cref="ProjectBudget"/>.
/// </summary>
public class Project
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

    public decimal Budget { get; set; }

    public DateOnly FirstDay { get; set; }

    /// <summary>Inclusive.</summary>
    public DateOnly LastDay { get; set; }

    /// <summary>No lower limit for the remaining budget.</summary>
    public bool MayOverdraw { get; set; }

    /// <summary>Whether a charge asks for a purpose.</summary>
    public ProjectPurposeMode PurposeMode { get; set; } = ProjectPurposeMode.Required;

    public List<ProjectMember> Members { get; set; } = [];
}

/// <summary>Whether a charge to a project asks for a purpose (spec projects, "Purpose of a charge").</summary>
public enum ProjectPurposeMode
{
    Required,
    Optional,
    None,
}

/// <summary>A user who may charge the project.</summary>
public class ProjectMember
{
    public int ProjectId { get; set; }

    public string UserId { get; set; } = "";
}

public enum ProjectChangeKind
{
    Created,
    Changed,
}

/// <summary>One entry of a project's history; <see cref="Fields"/> holds old and new lines per changed field (see <see cref="ProjectHistory"/>).</summary>
public class ProjectChange
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    /// <summary>UTC.</summary>
    public DateTime At { get; set; }

    /// <summary>Null after that account was deleted.</summary>
    public string? ActorId { get; set; }

    public ProjectChangeKind Kind { get; set; }

    public List<ProjectFieldChange> Fields { get; set; } = [];
}

/// <param name="Field">One of <see cref="ProjectHistory.Fields"/>.</param>
public sealed record ProjectFieldChange(string Field, IReadOnlyList<string> Before, IReadOnlyList<string> After);
