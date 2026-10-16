namespace Slotter.Authorization;

/// <summary>
/// The permission catalog. Add new capabilities here; they are written to the database on startup and
/// granted to the <see cref="RbacDefaults.AdminRole"/> role. Each permission needs the resource keys
/// <c>Permission_{Name}</c> and <c>Permission_{Name}_Description</c> (dots replaced by underscores).
/// </summary>
public static class Permissions
{
    public const string RolesManage = "Roles.Manage";
    public const string UsersManage = "Users.Manage";
    public const string EmailTemplatesEdit = "EmailTemplates.Edit";
    public const string ResourcesManage = "Resources.Manage";

    public static IReadOnlyList<string> All { get; } = [RolesManage, UsersManage, EmailTemplatesEdit, ResourcesManage];

    /// <summary>Name of the authorization policy that requires <paramref name="permission"/>.</summary>
    public static string Policy(string permission) => PermissionPolicyProvider.PolicyPrefix + permission;

    /// <summary>Resource key of the permission's display name; append <c>_Description</c> for its description.</summary>
    public static string ResourceKey(string permission) => "Permission_" + permission.Replace('.', '_');
}
