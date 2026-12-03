namespace Slotter.Authorization;

/// <summary>Fixed permission catalog (FR-004). The key is also the policy name.
/// Display name: resource <c>Permission_{Key}</c>, description: <c>Permission_{Key}_Description</c>.</summary>
public static class Permissions
{
    /// <summary>Role claim type that stores a permission key.</summary>
    public const string ClaimType = "permission";

    public const string ManageRoles = "ManageRoles";
    public const string ManageOpeningHours = "ManageOpeningHours";

    public static readonly IReadOnlyList<string> All = [ManageRoles, ManageOpeningHours];
}
