using Slotter.Authorization;
using Slotter.Bookables;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Tests.Bookings;
using Slotter.Users;

namespace Slotter.Tests.Authorization;

/// <summary>Members of roles used by resources or option values are changed only by members of the role or administrators.</summary>
public sealed class DeviceRoleMembersTests : BookingTestBase
{
    private async Task<string> RoleAsync(string name, params string[] permissions) =>
        (await F.Roles(Scope).SaveAsync(Admin, null, name, permissions)).Id!;

    private async Task<System.Security.Claims.ClaimsPrincipal> RoleManagerAsync()
    {
        var managers = await RoleAsync("Role managers", Permissions.ManageRoles, Permissions.ManageUsers);
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, managers, Ben.Id)).Succeeded);
        return P(Ben);
    }

    [Fact]
    public async Task Resource_role_needs_membership_for_member_changes()
    {
        await InitAsync();
        var ben = await RoleManagerAsync();
        var laser = await RoleAsync("Laser");
        var plain = await RoleAsync("Plain");
        await CreateResourceAsync("Laser cutter", r => { r.BookableByAll = false; r.Roles.Add(new ResourceRole { RoleId = laser, Kind = ResourceRoleKind.Access }); });
        var roles = F.Roles(Scope);

        // Equal (no) permissions do not count for a role that grants a device.
        Assert.Equal([RoleIssueCodes.RoleNotHeld], (await roles.AddMemberAsync(ben, laser, Jdoe.Id)).Errors);
        Assert.Equal([RoleIssueCodes.RoleNotHeld], (await roles.AddMemberAsync(ben, laser, Ben.Id)).Errors);
        Assert.Equal(RoleIssueCodes.RoleNotHeld, await roles.MemberChangeIssueAsync(ben, laser));
        var changeable = await roles.ChangeableRoleIdsAsync(ben);
        Assert.DoesNotContain(laser, changeable);
        Assert.Contains(plain, changeable);
        Assert.False(await F.IsInRoleAsync(Jdoe, "Laser"));

        // The user form names the reason instead of missing permissions.
        var created = await Scope.ServiceProvider.GetRequiredService<UserAdminService>()
            .CreateAsync(ben, new UserInput { UserName = "new", Email = "new@example.org", RoleIds = [laser] }, "Secret-123");
        Assert.Equal([new UserIssue(UserIssueCodes.Identity, Message: "Role_Err_RoleNotHeld")], created.Issues);

        // Administrators manage every role; members pass on and remove their role.
        Assert.True((await roles.AddMemberAsync(Admin, laser, Ben.Id)).Succeeded);
        Assert.True((await roles.AddMemberAsync(ben, laser, Jdoe.Id)).Succeeded);
        Assert.True((await roles.RemoveMemberAsync(ben, laser, Jdoe.Id)).Succeeded);
        Assert.Null(await roles.MemberChangeIssueAsync(ben, laser));
        Assert.Equal(RoleIssueCodes.RoleNotFound, await roles.MemberChangeIssueAsync(ben, "missing"));
    }

    [Fact]
    public async Task Option_value_role_needs_membership_and_permissions_still_count()
    {
        await InitAsync();
        var ben = await RoleManagerAsync();
        var resin = await RoleAsync("Resin trained");
        await CreateOptionAsync("Material", new ResourceOptionValue { Name = "Resin", UsableByAll = false, Roles = [new ResourceOptionValueRole { RoleId = resin }] });
        var roles = F.Roles(Scope);
        Assert.Equal([RoleIssueCodes.RoleNotHeld], (await roles.RemoveMemberAsync(ben, resin, Jdoe.Id)).Errors);

        // A device role with permissions the actor lacks is rejected for the permissions first.
        var staffDevice = await RoleAsync("Staff device", Permissions.ManageBackups);
        await CreateResourceAsync("Staff printer", r => { r.BookableByAll = false; r.Roles.Add(new ResourceRole { RoleId = staffDevice, Kind = ResourceRoleKind.Access }); });
        Assert.Equal([RoleIssueCodes.MissingPermissions], (await roles.AddMemberAsync(ben, staffDevice, Jdoe.Id)).Errors);
    }
}
