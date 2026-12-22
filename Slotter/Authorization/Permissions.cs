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

    /// <summary>Book resources for another user; cancel and change visible bookings of others. Guards no page; checked by the booking service.</summary>
    public const string BookForOthers = "BookForOthers";

    /// <summary>Book resources for oneself (booking access still required). Guards the booking page <c>/book</c>.</summary>
    public const string BookResources = "BookResources";

    /// <summary>With <see cref="BookForOthers"/>: book for a user without access to the resource or option value. Guards no page.</summary>
    public const string BookWithoutAccess = "BookWithoutAccess";

    /// <summary>List all bookings and open bookings of other users. Guards the tab "All bookings"; checked by the booking service.</summary>
    public const string ViewBookings = "ViewBookings";

    /// <summary>Open and complete ended bookings of all users with feedback for staff. Guards no page; checked by the booking service.</summary>
    public const string CompleteBookings = "CompleteBookings";

    /// <summary>Book into the buffers of a resource; the violation is only a warning. Guards no page; checked by the booking service.</summary>
    public const string IgnoreBufferTimes = "IgnoreBufferTimes";

    /// <summary>Book shorter than the minimum duration; the violation is only a warning. Guards no page; checked by the booking service.</summary>
    public const string IgnoreMinimumDuration = "IgnoreMinimumDuration";

    /// <summary>Create, change and delete blocked times. Guards <c>/blocks</c>; checked by the blocked time service.</summary>
    public const string ManageBlockedTimes = "ManageBlockedTimes";

    /// <summary>Create, change, cancel and delete events. Guards the event pages; checked by the event service.</summary>
    public const string ManageEvents = "ManageEvents";

    /// <summary>Preview and run data cleanups. Guards <c>/data-cleanup</c>; checked by the data cleanup service.</summary>
    public const string CleanUpData = "CleanUpData";

    /// <summary>Create, change and delete announcements. Guards <c>/announcements</c>; checked by the announcement service.</summary>
    public const string ManageAnnouncements = "ManageAnnouncements";

    /// <summary>List, create, download and delete backups and set the backup schedule. Guards <c>/backups</c> (with <see cref="RestoreBackups"/>); checked by the backup service.</summary>
    public const string ManageBackups = "ManageBackups";

    /// <summary>Preview and run restores, upload backups. Guards <c>/backups</c> (with <see cref="ManageBackups"/>); checked by the backup service.</summary>
    public const string RestoreBackups = "RestoreBackups";

    /// <summary>Policy (not a permission) for <c>/backups</c>: <see cref="ManageBackups"/> or <see cref="RestoreBackups"/>.</summary>
    public const string ManageOrRestoreBackups = "ManageOrRestoreBackups";

    /// <summary>Create, change and delete materials and record deliveries. Guards the material form; checked by the material service.</summary>
    public const string ManageMaterials = "ManageMaterials";

    /// <summary>Sell and use materials, cancel sales, write off quantities. Guards the selling and sales pages; checked by the material services.</summary>
    public const string SellMaterials = "SellMaterials";

    /// <summary>Count materials and correct their stock. Guards <c>/materials/stocktaking</c>; checked by the stocktaking service.</summary>
    public const string TakeInventory = "TakeInventory";

    /// <summary>Policy (not a permission) for the stock page of a material: <see cref="ManageMaterials"/> or <see cref="SellMaterials"/>.</summary>
    public const string ManageOrSellMaterials = "ManageOrSellMaterials";

    /// <summary>Claim type of a permission stored as role claim.</summary>
    public const string ClaimType = "slotter:permission";

    public static readonly IReadOnlyList<string> All = [ManageOpeningHours, ManageRoles, ViewEventLog, ManageUsers, ManageResources, BookResources, BookForOthers, BookWithoutAccess, ViewBookings, CompleteBookings, IgnoreBufferTimes, IgnoreMinimumDuration, ManageBlockedTimes, ManageEvents, CleanUpData, ManageAnnouncements, ManageBackups, RestoreBackups, ManageMaterials, SellMaterials, TakeInventory];

    /// <summary>
    /// Permissions that grant <paramref name="permission"/> in authorization checks: itself and, for <see cref="BookResources"/>,
    /// <see cref="BookForOthers"/> (booking for others includes booking for oneself).
    /// </summary>
    public static IReadOnlyList<string> GrantedBy(string permission) =>
        permission == BookResources ? [BookResources, BookForOthers] : [permission];

    /// <summary>Permissions grouped for display. Each permission is in exactly one category; UI name from resx <c>PermissionCategory_{Key}</c>.</summary>
    public static readonly IReadOnlyList<(string Key, IReadOnlyList<string> Permissions)> Categories =
    [
        ("Bookings", [BookResources, BookForOthers, BookWithoutAccess, ViewBookings, CompleteBookings, IgnoreBufferTimes, IgnoreMinimumDuration]),
        ("Resources", [ManageResources, ManageBlockedTimes, ManageEvents, ManageOpeningHours]),
        ("Materials", [ManageMaterials, SellMaterials, TakeInventory]),
        ("UsersAndRoles", [ManageUsers, ManageRoles]),
        ("System", [ViewEventLog, CleanUpData, ManageAnnouncements, ManageBackups, RestoreBackups]),
    ];

    /// <summary>Registers one policy per permission, evaluated by <see cref="PermissionHandler"/>.</summary>
    public static AuthorizationBuilder AddPermissionPolicies(this AuthorizationBuilder builder)
    {
        foreach (var permission in All)
        {
            builder.AddPolicy(permission, policy => policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(permission)));
        }

        builder.AddPolicy(ManageOrRestoreBackups,
            policy => policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(ManageBackups, RestoreBackups)));
        builder.AddPolicy(ManageOrSellMaterials,
            policy => policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(ManageMaterials, SellMaterials)));
        return builder;
    }
}
