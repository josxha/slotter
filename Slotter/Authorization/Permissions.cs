using Microsoft.AspNetCore.Authorization;

namespace Slotter.Authorization;

/// <summary>Permission names. Each permission is an authorization policy of the same name.</summary>
/// <remarks>
/// UI name and description come from resx keys <c>Permission_{Name}</c> and <c>Permission_{Name}_Description</c>.
/// Members of <see cref="BuiltInRoles.Administrator"/> hold every permission.
/// </remarks>
public static class Permissions
{
    public const string ManageOpeningHours = "ManageOpeningHours";
    /// <summary>Create, change and delete roles. Guards the role pages (with <see cref="ManageRoleMembers"/>); checked by the role service.</summary>
    public const string ManageRoles = "ManageRoles";

    /// <summary>Add and remove members of roles, also in the user form. Guards the role pages (with <see cref="ManageRoles"/>); checked by the role service.</summary>
    public const string ManageRoleMembers = "ManageRoleMembers";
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

    /// <summary>Book further ahead than the booking horizon; the violation is only a warning. Guards no page; checked by the booking service.</summary>
    public const string IgnoreBookingHorizon = "IgnoreBookingHorizon";

    /// <summary>Create, change and delete blocked times. Guards <c>/blocks</c>; checked by the blocked time service.</summary>
    public const string ManageBlockedTimes = "ManageBlockedTimes";

    /// <summary>Create, change, cancel and delete events. Guards the event pages; checked by the event service.</summary>
    public const string ManageEvents = "ManageEvents";

    /// <summary>Create, change, copy and delete event templates. Guards <c>/events/templates</c>; checked by the event template service.</summary>
    public const string ManageEventTemplates = "ManageEventTemplates";

    /// <summary>Preview and run data cleanups. Guards <c>/data-cleanup</c>; checked by the data cleanup service.</summary>
    public const string CleanUpData = "CleanUpData";

    /// <summary>Create, change and delete announcements. Guards <c>/announcements</c>; checked by the announcement service.</summary>
    public const string ManageAnnouncements = "ManageAnnouncements";

    /// <summary>Create, change, restore and delete wiki pages; read all pages. Guards the wiki edit and history pages; the wiki service checks it for changes and for reading pages of other audiences.</summary>
    public const string ManageWiki = "ManageWiki";

    /// <summary>Create project pages and rebuilds. Checked by the project service and the project pages.</summary>
    public const string CreateProjects = "CreateProjects";

    /// <summary>Edit, delete, restore and change the members of every project page. Checked by the project service.</summary>
    public const string ModerateProjects = "ModerateProjects";

    /// <summary>Create, change and delete question pools, questions and quizzes. Checked by the quiz service and the quiz management pages.</summary>
    public const string ManageQuizzes = "ManageQuizzes";

    /// <summary>View and delete the quiz attempts of all users. Checked by the quiz service and the results page.</summary>
    public const string ViewQuizResults = "ViewQuizResults";

    /// <summary>Policy for the quiz list: <see cref="ManageQuizzes"/> or <see cref="ViewQuizResults"/>.</summary>
    public const string ManageOrViewQuizzes = "ManageOrViewQuizzes";

    /// <summary>Change and reset email templates. Guards <c>/email-templates</c>; checked by the email template service.</summary>
    public const string ManageEmailTemplates = "ManageEmailTemplates";

    /// <summary>List, create, download and delete backups and set the backup schedule. Guards <c>/backups</c> (with <see cref="RestoreBackups"/>); checked by the backup service.</summary>
    public const string ManageBackups = "ManageBackups";

    /// <summary>Preview and run restores, upload backups. Guards <c>/backups</c> (with <see cref="ManageBackups"/>); checked by the backup service.</summary>
    public const string RestoreBackups = "RestoreBackups";

    /// <summary>Policy (not a permission) for <c>/backups</c>: <see cref="ManageBackups"/> or <see cref="RestoreBackups"/>.</summary>
    public const string ManageOrRestoreBackups = "ManageOrRestoreBackups";

    /// <summary>Policy (not a permission) for the role pages: <see cref="ManageRoles"/> or <see cref="ManageRoleMembers"/>.</summary>
    public const string ManageRolesOrMembers = "ManageRolesOrMembers";

    /// <summary>View usage statistics of all resources and export the counted bookings. Guards <c>/statistics</c>; checked by the statistics service.</summary>
    public const string ViewStatistics = "ViewStatistics";

    /// <summary>Create budgets; the creator cannot change them afterwards. Guards <c>/budgets/new</c> (with <see cref="ManageBudgets"/>); checked by the budget service.</summary>
    public const string CreateBudgets = "CreateBudgets";

    /// <summary>See, change and delete all budgets. Guards <c>/budgets/{id}/edit</c>; checked by the budget service.</summary>
    public const string ManageBudgets = "ManageBudgets";

    /// <summary>Set "may be overdrawn" on a budget. Guards no page; checked by the budget service.</summary>
    public const string AllowBudgetOverdrafts = "AllowBudgetOverdrafts";

    /// <summary>View every wallet, credit and debit it, refund manual payments to it. Guards <c>/wallets</c>; checked by the wallet service.</summary>
    public const string ManageWallets = "ManageWallets";

    /// <summary>Policy (not a permission) for <c>/budgets/new</c>: <see cref="CreateBudgets"/> or <see cref="ManageBudgets"/>.</summary>
    public const string CreateOrManageBudgets = "CreateOrManageBudgets";

    /// <summary>View Slotter as one or more roles (view-as). Guards <c>/view-as</c> (with <see cref="ViewAsUsers"/>); checked by the view service.</summary>
    public const string ViewAsRoles = "ViewAsRoles";

    /// <summary>View Slotter as another user (view-as). Guards <c>/view-as</c> (with <see cref="ViewAsRoles"/>); checked by the view service.</summary>
    public const string ViewAsUsers = "ViewAsUsers";

    /// <summary>Policy (not a permission) for <c>/view-as</c>: <see cref="ViewAsRoles"/> or <see cref="ViewAsUsers"/>.</summary>
    public const string ViewAsRolesOrUsers = "ViewAsRolesOrUsers";

    /// <summary>Claim type of a permission stored as role claim.</summary>
    public const string ClaimType = "slotter:permission";

    public static readonly IReadOnlyList<string> All = [ManageOpeningHours, ManageRoles, ManageRoleMembers, ViewEventLog, ManageUsers, ManageResources, BookResources, BookForOthers, BookWithoutAccess, ViewBookings, CompleteBookings, IgnoreBufferTimes, IgnoreMinimumDuration, IgnoreBookingHorizon, ManageBlockedTimes, ManageEvents, ManageEventTemplates, CleanUpData, ManageAnnouncements, ManageWiki, ManageEmailTemplates, ManageBackups, RestoreBackups, ViewStatistics, CreateBudgets, ManageBudgets, AllowBudgetOverdrafts, ManageWallets, ViewAsRoles, ViewAsUsers, CreateProjects, ModerateProjects, ManageQuizzes, ViewQuizResults];

    /// <summary>
    /// Permissions that grant <paramref name="permission"/> in authorization checks: itself and, for <see cref="BookResources"/>,
    /// <see cref="BookForOthers"/> (booking for others includes booking for oneself).
    /// </summary>
    public static IReadOnlyList<string> GrantedBy(string permission) =>
        permission == BookResources ? [BookResources, BookForOthers] : [permission];

    /// <summary>Permissions grouped for display. Each permission is in exactly one category; UI name from resx <c>PermissionCategory_{Key}</c>.</summary>
    public static readonly IReadOnlyList<(string Key, IReadOnlyList<string> Permissions)> Categories =
    [
        ("Bookings", [BookResources, BookForOthers, BookWithoutAccess, ViewBookings, CompleteBookings, IgnoreBufferTimes, IgnoreMinimumDuration, IgnoreBookingHorizon]),
        ("Resources", [ManageResources, ManageBlockedTimes, ManageEvents, ManageEventTemplates, ManageOpeningHours, ViewStatistics]),
        ("Budgets", [CreateBudgets, ManageBudgets, AllowBudgetOverdrafts]),
        ("Wallets", [ManageWallets]),
        ("Projects", [CreateProjects, ModerateProjects]),
        ("Quizzes", [ManageQuizzes, ViewQuizResults]),
        ("UsersAndRoles", [ManageUsers, ManageRoles, ManageRoleMembers, ViewAsRoles, ViewAsUsers]),
        ("System", [ViewEventLog, CleanUpData, ManageAnnouncements, ManageWiki, ManageEmailTemplates, ManageBackups, RestoreBackups]),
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
        builder.AddPolicy(CreateOrManageBudgets,
            policy => policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(CreateBudgets, ManageBudgets)));
        builder.AddPolicy(ManageRolesOrMembers,
            policy => policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(ManageRoles, ManageRoleMembers)));
        builder.AddPolicy(ManageOrViewQuizzes,
            policy => policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(ManageQuizzes, ViewQuizResults)));
        builder.AddPolicy(ViewAsRolesOrUsers,
            policy => policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(ViewAsRoles, ViewAsUsers)));
        return builder;
    }
}
