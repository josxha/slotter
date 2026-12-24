using Microsoft.Extensions.Localization;
using Slotter.Authorization;
using Slotter.Resources;

namespace Slotter.Components.Pages.Roles;

/// <summary>Localized texts for role pages.</summary>
public static class RoleText
{
    /// <summary>Message for an issue code; <paramref name="detail"/> fills <c>{0}</c> where the text has one.</summary>
    public static string Issue(string code, IStringLocalizer<AppStrings> l, string? detail = null) => l[$"Role_Err_{code}", detail ?? ""];

    public static string PermissionName(string permission, IStringLocalizer<AppStrings> l) => l[$"Permission_{permission}"];

    public static string PermissionDescription(string permission, IStringLocalizer<AppStrings> l) => l[$"Permission_{permission}_Description"];

    public static string PermissionSummary(RoleSummary role, IStringLocalizer<AppStrings> l) =>
        role.HoldsAllPermissions ? l["Role_AllPermissions"]
        : role.Permissions.Count == 0 ? l["Role_NoPermissions"]
        : string.Join(", ", role.Permissions.Select(p => PermissionName(p, l)));
}
