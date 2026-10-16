namespace Slotter.Authorization;

/// <summary>The "Rbac" configuration section.</summary>
public sealed class RbacOptions
{
    public const string SectionName = "Rbac";

    /// <summary>
    /// User names or email addresses that are added to the <see cref="RbacDefaults.AdminRole"/> role on startup.
    /// Users are never removed from the role by this setting.
    /// </summary>
    public List<string> AdminUsers { get; set; } = [];
}
