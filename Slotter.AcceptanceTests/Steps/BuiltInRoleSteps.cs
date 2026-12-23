using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Arranges the permissions of the built-in role `Signed-in users` through <see cref="RoleService"/>.</summary>
[Binding]
public sealed class BuiltInRoleSteps(SlotterDriver driver)
{
    [Given(@"^`Signed-in users` holds ""([^""]+)""$")]
    public Task Holds(string permission) => SetAsync([SlotterDriver.Permission(permission)]);

    [Given(@"^`Signed-in users` holds no permission$")]
    public Task HoldsNone() => SetAsync([]);

    private async Task SetAsync(string[] permissions)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<RoleService, RoleResult>(s => s.SaveAsync(admin, BuiltInRoles.SignedInUsersId, Roles.SignedInUsers, permissions));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors));
    }
}
