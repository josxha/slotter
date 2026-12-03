namespace Slotter.Roles;

/// <summary>Editor model of a role.</summary>
public sealed class RoleInput
{
    public const int NameMaxLength = 64;
    public const int DescriptionMaxLength = 256;

    /// <summary>Null for a new role.</summary>
    public string? Id { get; set; }

    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public HashSet<string> Permissions { get; set; } = [];

    /// <summary>Concurrency stamp the editor started from (FR-015).</summary>
    public string? ConcurrencyStamp { get; set; }
}
