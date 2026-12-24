using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Tests.Bookings;
using Slotter.Users;

namespace Slotter.Tests.Authorization;

/// <summary>"Manage role members" changes members, "Manage roles" changes roles; both only for roles whose permissions the actor holds.</summary>
public sealed class RoleMemberPermissionTests : BookingTestBase
{
    private async Task<string> RoleAsync(string name, params string[] permissions) =>
        (await F.Roles(Scope).SaveAsync(Admin, null, name, permissions)).Id!;

    private async Task<System.Security.Claims.ClaimsPrincipal> GrantAsync(string roleName, params string[] permissions)
    {
        var role = await RoleAsync(roleName, permissions);
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, role, Ben.Id)).Succeeded);
        return P(Ben);
    }

    [Fact]
    public async Task Member_managers_grant_device_roles_and_pass_on_only_held_permissions()
    {
        await InitAsync();
        var ben = await GrantAsync("Member managers", Permissions.ManageRoleMembers, Permissions.ManageUsers);
        var plotter = await RoleAsync("Plotter");
        await CreateResourceAsync("Plotter", r => { r.BookableByAll = false; r.Roles.Add(new ResourceRole { RoleId = plotter, Kind = ResourceRoleKind.Access }); });
        var roles = F.Roles(Scope);

        Assert.Null(await roles.MemberChangeIssueAsync(ben, plotter));
        Assert.True((await roles.AddMemberAsync(ben, plotter, Ben.Id)).Succeeded);
        Assert.True(await F.IsInRoleAsync(Ben, "Plotter"));
        Assert.True((await roles.RemoveMemberAsync(ben, plotter, Ben.Id)).Succeeded);

        var backups = await RoleAsync("Backup staff", Permissions.ManageBackups);
        Assert.Equal([RoleIssueCodes.MissingPermissions], (await roles.AddMemberAsync(ben, backups, Jdoe.Id)).Errors);
        Assert.Equal([RoleIssueCodes.AdministratorsOnly], (await roles.AddMemberAsync(ben, await F.AdministratorRoleIdAsync(), Ben.Id)).Errors);
        Assert.Equal(RoleIssueCodes.RoleNotFound, await roles.MemberChangeIssueAsync(ben, "missing"));
        var changeable = await roles.ChangeableRoleIdsAsync(ben);
        Assert.Contains(plotter, changeable);
        Assert.DoesNotContain(backups, changeable);

        // Member managers neither create, change nor delete roles.
        Assert.False(await roles.CanManageRolesAsync(ben));
        Assert.Equal([RoleIssueCodes.NotPermitted], (await roles.SaveAsync(ben, null, "New role", [])).Errors);
        Assert.Equal([RoleIssueCodes.NotPermitted], (await roles.DeleteAsync(ben, plotter)).Errors);
        Assert.NotEmpty(await roles.GetAllAsync(ben));

        // The user form assigns the device role.
        var created = await Scope.ServiceProvider.GetRequiredService<UserAdminService>()
            .CreateAsync(ben, new UserInput { UserName = "new", Email = "new@example.org", RoleIds = [plotter] }, "Secret-123");
        Assert.True(created.Succeeded);
    }

    [Fact]
    public async Task Role_managers_without_member_permission_change_no_members()
    {
        await InitAsync();
        var ben = await GrantAsync("Role managers", Permissions.ManageRoles, Permissions.ManageUsers);
        var plain = await RoleAsync("Plain");
        var roles = F.Roles(Scope);

        Assert.True(await roles.CanManageRolesAsync(ben));
        Assert.True((await roles.SaveAsync(ben, null, "Another", [])).Succeeded);
        Assert.Equal([RoleIssueCodes.NotPermitted], (await roles.AddMemberAsync(ben, plain, Jdoe.Id)).Errors);
        Assert.Equal([RoleIssueCodes.NotPermitted], (await roles.RemoveMemberAsync(ben, plain, Jdoe.Id)).Errors);
        Assert.Equal(RoleIssueCodes.NotPermitted, await roles.MemberChangeIssueAsync(ben, plain));
        Assert.Empty(await roles.ChangeableRoleIdsAsync(ben));
        Assert.Empty(await roles.SearchUsersAsync(ben, plain, "jdoe"));

        var users = Scope.ServiceProvider.GetRequiredService<UserAdminService>();
        Assert.False(await users.CanAssignRolesAsync(ben));
        var created = await users.CreateAsync(ben, new UserInput { UserName = "new", Email = "new@example.org", RoleIds = [plain] }, "Secret-123");
        Assert.Equal(UserIssueCodes.RolesNotPermitted, created.Issues[0].Code);
    }
}
