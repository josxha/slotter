using Microsoft.AspNetCore.Authorization;

namespace Slotter.Authorization;

/// <summary>Permission names. Each permission is an authorization policy of the same name.</summary>
/// <remarks>
/// UI name and description come from resx keys <c>Permission_{Name}</c> and <c>Permission_{Name}_Description</c>.
/// Members of <see cref="Roles.Administrator"/> hold every permission.
/// </remarks>
public static class Permissions
{
    public const string ManageOpeningHours = "ManageOpeningHours";
    public const string ManageRoles = "ManageRoles";
    public const string ViewEventLog = "ViewEventLog";
    public const string ManageUsers = "ManageUsers";
    public const string ManageResources = "ManageResources";

    /// <summary>Book resources for another user; cancel and change bookings of others. Part of <see cref="Policies.CanBook"/>.</summary>
    public const string BookForOthers = "BookForOthers";

    /// <summary>Book resources for oneself (booking access still required). Part of <see cref="Policies.CanBook"/>.</summary>
    public const string BookResources = "BookResources";

    /// <summary>With <see cref="BookForOthers"/>: book for a user without access to the resource or option value. Guards no page.</summary>
    public const string BookWithoutAccess = "BookWithoutAccess";

    /// <summary>Claim type of a permission stored as role claim.</summary>
    public const string ClaimType = "slotter:permission";

    public static readonly IReadOnlyList<string> All = [ManageOpeningHours, ManageRoles, ViewEventLog, ManageUsers, ManageResources, BookResources, BookForOthers, BookWithoutAccess];

    /// <summary>Registers one policy per permission, evaluated by <see cref="PermissionHandler"/>.</summary>
    public static AuthorizationBuilder AddPermissionPolicies(this AuthorizationBuilder builder)
    {
        foreach (var permission in All)
        {
            builder.AddPolicy(permission, policy => policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(permission)));
        }

        builder.AddPolicy(Policies.CanBook, policy => policy.RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(BookResources, BookForOthers)));
        return builder;
    }
}

/// <summary>Policies that combine permissions. They are not permissions and cannot be granted to roles.</summary>
public static class Policies
{
    /// <summary>Holds <see cref="Permissions.BookResources"/> or <see cref="Permissions.BookForOthers"/>: may open the booking pages.</summary>
    public const string CanBook = "CanBook";
}
