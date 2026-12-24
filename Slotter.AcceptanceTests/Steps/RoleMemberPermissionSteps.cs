using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Role pages with only one of "Manage roles" and "Manage role members". The user holds every other permission, so the roles
/// the scenarios open (with "Manage opening hours") are not rejected for missing permissions.
/// </summary>
[Binding]
[Scope(Feature = "role-management-ui")]
public sealed class RoleMemberPermissionSteps(SlotterDriver driver)
{
    [Given(@"^a user who holds ""Manage role members"" but not ""Manage roles""$")]
    public Task MembersOnly() => driver.CreateUserAsync(AccountSteps.DefaultUser, Permissions.All.Except([Permissions.ManageRoles]).ToList());

    [Given(@"^a user who holds ""Manage roles"" but not ""Manage role members""$")]
    public Task RolesOnly() => driver.CreateUserAsync(AccountSteps.DefaultUser, Permissions.All.Except([Permissions.ManageRoleMembers]).ToList());
}
