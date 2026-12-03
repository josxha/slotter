using Slotter.Authorization;
using Slotter.Data;
using Slotter.Roles;

namespace Slotter.Tests;

public sealed class RoleServiceTests : RoleTestBase
{
    // Story 1

    [Fact]
    public async Task Create_RoleWithPermission_IsListedWithoutUsers()
    {
        var id = await CreateRoleAsync("Shift staff", Permissions.ManageOpeningHours);

        var role = await GetRoleAsync(id);
        Assert.Equal("Shift staff", role.Name);
        Assert.Equal([Permissions.ManageOpeningHours], role.Permissions);
        Assert.Equal(0, role.UserCount);
    }

    [Fact]
    public async Task Edit_ReplacesPermissions()
    {
        var id = await CreateRoleAsync("Shift staff", Permissions.ManageOpeningHours);
        var role = await GetRoleAsync(id);

        var result = await Roles.SaveAsync(As(Admin), new RoleInput
        {
            Id = id, Name = role.Name, Permissions = [Permissions.ManageRoles], ConcurrencyStamp = role.ConcurrencyStamp
        });

        Assert.True(result.Succeeded);
        Assert.Equal([Permissions.ManageRoles], (await GetRoleAsync(id)).Permissions);
    }

    [Fact]
    public async Task Create_DuplicateNameIgnoringCase_IsRejected()
    {
        await CreateRoleAsync("Shift staff");

        var result = await Roles.SaveAsync(As(Admin), new RoleInput { Name = " shift STAFF " });

        Assert.Equal("Roles_Error_NameInUse", Assert.Single(result.Errors).Key);
    }

    [Fact]
    public async Task Create_WithoutPermissions_GrantsNothing()
    {
        var id = await CreateRoleAsync("Viewer");
        AddUser("v", roles: id);

        Assert.Empty((await GetRoleAsync(id)).Permissions);
        Assert.False(await HasAsync("v", Permissions.ManageOpeningHours));
        Assert.False(await HasAsync("v", Permissions.ManageRoles));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_EmptyName_IsRejected(string name)
    {
        var result = await Roles.SaveAsync(As(Admin), new RoleInput { Name = name });

        Assert.Equal("Roles_Error_NameRequired", Assert.Single(result.Errors).Key);
    }

    [Fact]
    public async Task Edit_Concurrent_SecondSaveIsRejected()
    {
        var id = await CreateRoleAsync("Shift staff", Permissions.ManageOpeningHours);
        var stale = (await GetRoleAsync(id)).ConcurrencyStamp;

        var first = await Roles.SaveAsync(As(Admin), new RoleInput { Id = id, Name = "Shift staff A", ConcurrencyStamp = stale });
        var second = await Roles.SaveAsync(As(Admin), new RoleInput { Id = id, Name = "Shift staff B", ConcurrencyStamp = stale });

        Assert.True(first.Succeeded);
        Assert.Equal("Roles_Error_Conflict", Assert.Single(second.Errors).Key);
        Assert.Equal("Shift staff A", (await GetRoleAsync(id)).Name);
    }

    [Fact]
    public async Task Edit_UnknownPermissionKey_IsIgnored()
    {
        var id = await CreateRoleAsync("Shift staff", "DoesNotExist", Permissions.ManageOpeningHours);

        Assert.Equal([Permissions.ManageOpeningHours], (await GetRoleAsync(id)).Permissions);
    }

    // Story 2

    [Fact]
    public async Task Assign_GrantsPermissionWithoutNewSignIn()
    {
        var id = await CreateRoleAsync("Shift staff", Permissions.ManageOpeningHours);
        AddUser("a");
        Assert.False(await HasAsync("a", Permissions.ManageOpeningHours));

        Assert.True((await Roles.AddToRoleAsync(As(Admin), "a", id)).Succeeded);

        // Same principal (cookie unchanged): the permission applies on the next check.
        Assert.True(await HasAsync("a", Permissions.ManageOpeningHours));
        Assert.False(await HasAsync("a", Permissions.ManageRoles));
    }

    [Fact]
    public async Task Permissions_AreUnionOfRoles()
    {
        var shift = await CreateRoleAsync("Shift staff", Permissions.ManageOpeningHours);
        var viewer = await CreateRoleAsync("Viewer");
        var roleManagers = await CreateRoleAsync("Role managers", Permissions.ManageRoles);
        AddUser("a", roles: [shift, viewer, roleManagers]);

        Assert.True(await HasAsync("a", Permissions.ManageOpeningHours));
        Assert.True(await HasAsync("a", Permissions.ManageRoles));
    }

    [Fact]
    public async Task Remove_RevokesPermissionOnNextCheck()
    {
        var id = await CreateRoleAsync("Shift staff", Permissions.ManageOpeningHours);
        AddUser("a", roles: id);
        Assert.True(await HasAsync("a", Permissions.ManageOpeningHours));

        Assert.True((await Roles.RemoveFromRoleAsync(As(Admin), "a", id)).Succeeded);

        Assert.False(await HasAsync("a", Permissions.ManageOpeningHours));
    }

    [Fact]
    public async Task Assign_Twice_IsNoChange()
    {
        var id = await CreateRoleAsync("Shift staff");
        AddUser("a", roles: id);

        Assert.True((await Roles.AddToRoleAsync(As(Admin), "a", id)).Succeeded);
        Assert.Equal(1, (await GetRoleAsync(id)).UserCount);
    }

    [Theory]
    [InlineData("mül", "mueller")]
    [InlineData("MÜL", "mueller")]
    [InlineData("anna", "mueller")]
    [InlineData("anna müller", "mueller")]
    [InlineData("example.org", "mueller")]
    [InlineData("muel", "mueller")]
    public async Task Search_MatchesPartialCaseInsensitive(string text, string expected)
    {
        AddUser("mueller", "Anna", "Müller", "anna@example.org");
        AddUser("schmidt", "Bernd", "Schmidt", "bernd@example.com");

        var result = await Roles.SearchUsersAsync(As(Admin), text);

        Assert.Equal(expected, Assert.Single(result.Users).Id);
    }

    [Fact]
    public async Task Search_FirstAndLastNameOfDifferentUsers_DoesNotMatch()
    {
        AddUser("mueller", "Anna", "Müller");
        AddUser("schmidt", "Bernd", "Schmidt");

        Assert.Empty((await Roles.SearchUsersAsync(As(Admin), "anna schmidt")).Users);
    }

    [Fact]
    public async Task Search_ListsRolesOfUsers_AndLimitsResults()
    {
        var id = await CreateRoleAsync("Shift staff");
        for (var i = 0; i < RoleService.SearchLimit + 5; i++)
        {
            AddUser($"user{i:D3}", "Test", $"User {i:D3}", roles: i == 0 ? [id] : []);
        }

        var result = await Roles.SearchUsersAsync(As(Admin), "test");

        Assert.Equal(RoleService.SearchLimit, result.Users.Count);
        Assert.Equal(RoleService.SearchLimit + 5, result.Total);
        Assert.Equal([id], result.Users.Single(u => u.Id == "user000").RoleIds);
    }

    // Story 3

    [Fact]
    public async Task Commands_WithoutPermission_AreDenied()
    {
        var id = await CreateRoleAsync("Shift staff", Permissions.ManageOpeningHours);
        AddUser("b", roles: id);

        foreach (var user in new[] { As("b"), As(null) })
        {
            Assert.False(await Roles.CanManageAsync(user));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Roles.ListAsync(user));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Roles.SearchUsersAsync(user, ""));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Roles.GetMembersAsync(user, id));
            AssertDenied(await Roles.SaveAsync(user, new RoleInput { Name = "X" }));
            AssertDenied(await Roles.DeleteAsync(user, id));
            AssertDenied(await Roles.AddToRoleAsync(user, "b", ApplicationRole.AdministratorId));
            AssertDenied(await Roles.RemoveFromRoleAsync(user, Admin, ApplicationRole.AdministratorId));
        }

        Assert.Single((await Roles.ListAsync(As(Admin))).Single(r => r.IsSystem).Permissions, Permissions.ManageRoles);
    }

    private static void AssertDenied(RoleResult result) =>
        Assert.Equal("Roles_Error_AccessDenied", Assert.Single(result.Errors).Key);

    [Fact]
    public async Task OwnManageRolesRemoved_NextCommandIsDeniedWithMessage()
    {
        var managers = await CreateRoleAsync("Role managers", Permissions.ManageRoles);
        AddUser("m", roles: managers);

        Assert.True((await Roles.RemoveFromRoleAsync(As("m"), "m", managers)).Succeeded);

        AssertDenied(await Roles.SaveAsync(As("m"), new RoleInput { Name = "Late" }));
        Assert.DoesNotContain(await Roles.ListAsync(As(Admin)), r => r.Name == "Late");
    }

    [Fact]
    public async Task ManageRoles_GrantsFullAdministration()
    {
        // Decision 2026-12-03 (spec FR-005a): "Manage roles" may also change the members of "Administrator".
        var managers = await CreateRoleAsync("Role managers", Permissions.ManageRoles);
        AddUser("m", roles: managers);

        Assert.True((await Roles.AddToRoleAsync(As("m"), "m", ApplicationRole.AdministratorId)).Succeeded);
        Assert.True((await Roles.RemoveFromRoleAsync(As("m"), Admin, ApplicationRole.AdministratorId)).Succeeded);
        Assert.True(await HasAsync("m", Permissions.ManageOpeningHours));
    }

    [Fact]
    public async Task Remove_UnknownUserOrRole_IsRejected()
    {
        var id = await CreateRoleAsync("Shift staff");

        Assert.Equal("Roles_Error_UserNotFound", Assert.Single((await Roles.RemoveFromRoleAsync(As(Admin), "nobody", id)).Errors).Key);
        Assert.Equal("Roles_Error_NotFound", Assert.Single((await Roles.RemoveFromRoleAsync(As(Admin), Admin, "missing")).Errors).Key);
    }

    [Fact]
    public async Task UserWithoutRoles_HasNoPermission()
    {
        AddUser("b");

        foreach (var permission in Permissions.All)
        {
            Assert.False(await HasAsync("b", permission));
        }
    }

    // Story 4

    [Fact]
    public async Task Administrator_HoldsAllPermissions()
    {
        var admin = (await Roles.ListAsync(As(Admin))).Single(r => r.Id == ApplicationRole.AdministratorId);

        Assert.True(admin.IsSystem);
        Assert.Equal(Permissions.All, admin.Permissions);
        foreach (var permission in Permissions.All)
        {
            Assert.True(await HasAsync(Admin, permission));
        }
    }

    [Fact]
    public async Task RemoveLastAdministrator_IsRejected()
    {
        var result = await Roles.RemoveFromRoleAsync(As(Admin), Admin, ApplicationRole.AdministratorId);

        Assert.Equal("Roles_Error_LastAdministrator", Assert.Single(result.Errors).Key);
        Assert.True(await HasAsync(Admin, Permissions.ManageRoles));
    }

    [Fact]
    public async Task RemoveAdministrator_WithSecondMember_IsAllowed()
    {
        AddUser("c", roles: ApplicationRole.AdministratorId);

        Assert.True((await Roles.RemoveFromRoleAsync(As(Admin), Admin, ApplicationRole.AdministratorId)).Succeeded);
        Assert.False(await HasAsync(Admin, Permissions.ManageRoles));
        Assert.Equal("Roles_Error_LastAdministrator",
            Assert.Single((await Roles.RemoveFromRoleAsync(As("c"), "c", ApplicationRole.AdministratorId)).Errors).Key);
    }

    [Fact]
    public async Task Administrator_CannotBeEditedOrDeleted()
    {
        var admin = await GetRoleAsync(ApplicationRole.AdministratorId);

        var rename = await Roles.SaveAsync(As(Admin), new RoleInput
        {
            Id = admin.Id, Name = "Root", Permissions = [], ConcurrencyStamp = admin.ConcurrencyStamp
        });
        var delete = await Roles.DeleteAsync(As(Admin), admin.Id);

        Assert.Equal("Roles_Error_SystemRole", Assert.Single(rename.Errors).Key);
        Assert.Equal("Roles_Error_SystemRole", Assert.Single(delete.Errors).Key);
        Assert.Equal("Administrator", (await GetRoleAsync(admin.Id)).Name);
    }

    [Fact]
    public async Task Create_RoleNamedAdministrator_IsRejected()
    {
        var result = await Roles.SaveAsync(As(Admin), new RoleInput { Name = "administrator" });

        Assert.Equal("Roles_Error_NameInUse", Assert.Single(result.Errors).Key);
    }

    // Story 5

    [Fact]
    public async Task Delete_UnassignedRole_RemovesIt()
    {
        var id = await CreateRoleAsync("Old");

        Assert.True((await Roles.DeleteAsync(As(Admin), id)).Succeeded);
        Assert.DoesNotContain(await Roles.ListAsync(As(Admin)), r => r.Id == id);
    }

    [Fact]
    public async Task Delete_AssignedRole_ListsMembers_ThenRemovesAssignmentsAndPermissions()
    {
        var id = await CreateRoleAsync("Shift staff", Permissions.ManageOpeningHours);
        AddUser("u1", "Anna", "Müller", roles: id);
        AddUser("u2", "Bernd", "Schmidt", roles: id);
        AddUser("u3", roles: id);

        var members = await Roles.GetMembersAsync(As(Admin), id);
        var result = await Roles.DeleteAsync(As(Admin), id);

        Assert.Equal(["Anna Müller (u1)", "Bernd Schmidt (u2)", "u3"], members);
        Assert.True(result.Succeeded);
        Assert.False(await HasAsync("u1", Permissions.ManageOpeningHours));
        using var db = CreateDb();
        Assert.Empty(db.UserRoles.Where(ur => ur.RoleId == id));
        Assert.Empty(db.RoleClaims.Where(rc => rc.RoleId == id));
    }

    [Fact]
    public async Task Delete_MembersChangedSinceConfirmation_IsRejected()
    {
        var id = await CreateRoleAsync("Shift staff");
        AddUser("u1", roles: id);
        var shown = (await Roles.GetMembersAsync(As(Admin), id)).Count;
        AddUser("u2", roles: id); // assigned while the confirmation is open

        var result = await Roles.DeleteAsync(As(Admin), id, shown);

        Assert.Equal("Roles_Error_MembersChanged", Assert.Single(result.Errors).Key);
        Assert.Equal(2, (await GetRoleAsync(id)).UserCount);
        Assert.True((await Roles.DeleteAsync(As(Admin), id, 2)).Succeeded);
    }

    [Fact]
    public async Task Delete_OneOfTwoRoles_KeepsOtherPermissions()
    {
        var shift = await CreateRoleAsync("Shift staff", Permissions.ManageOpeningHours);
        var managers = await CreateRoleAsync("Role managers", Permissions.ManageRoles);
        AddUser("a", roles: [shift, managers]);

        await Roles.DeleteAsync(As(Admin), shift);

        Assert.False(await HasAsync("a", Permissions.ManageOpeningHours));
        Assert.True(await HasAsync("a", Permissions.ManageRoles));
    }

    [Fact]
    public async Task Rename_KeepsAssignments()
    {
        var id = await CreateRoleAsync("Shift staff", Permissions.ManageOpeningHours);
        AddUser("a", roles: id);
        var role = await GetRoleAsync(id);

        await Roles.SaveAsync(As(Admin), new RoleInput
        {
            Id = id, Name = "Shift team", Permissions = [.. role.Permissions], ConcurrencyStamp = role.ConcurrencyStamp
        });

        Assert.Equal(1, (await GetRoleAsync(id)).UserCount);
        Assert.True(await HasAsync("a", Permissions.ManageOpeningHours));
    }

    [Fact]
    public async Task DeleteUser_RemovesAssignments()
    {
        var id = await CreateRoleAsync("Shift staff");
        AddUser("a", roles: id);

        using (var db = CreateDb())
        {
            db.Users.Remove(db.Users.Single(u => u.Id == "a"));
            db.SaveChanges();
        }

        Assert.Equal(0, (await GetRoleAsync(id)).UserCount);
    }

    [Fact]
    public async Task IsLastAdministrator_DetectsOnlyMember()
    {
        AddUser("c");
        using var db = CreateDb();

        Assert.True(await RoleService.IsLastAdministratorAsync(db, Admin));
        Assert.False(await RoleService.IsLastAdministratorAsync(db, "c"));
    }
}
