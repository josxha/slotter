using Microsoft.AspNetCore.Identity;

namespace Slotter.Data;

/// <summary>Role with a set of permissions (role claims of type <see cref="Authorization.Permissions.ClaimType"/>).</summary>
public class ApplicationRole : IdentityRole
{
    /// <summary>Id of the system role "Administrator". It holds all permissions.</summary>
    public const string AdministratorId = "administrator";

    public const string AdministratorName = "Administrator";

    public string? Description { get; set; }

    /// <summary>True only for "Administrator": cannot be renamed, deleted or have permissions changed.</summary>
    public bool IsSystem { get; set; }
}
