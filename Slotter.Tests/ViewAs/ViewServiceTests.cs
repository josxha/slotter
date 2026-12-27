using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Bookings;
using Slotter.Users;
using Slotter.ViewAs;

namespace Slotter.Tests.ViewAs;

/// <summary>Starting, checking and ending views as roles or as a user (view-as), and roles and permissions inside a view.</summary>
public sealed class ViewServiceTests : BookingTestBase
{
    private ViewService Views => Scope.ServiceProvider.GetRequiredService<ViewService>();

    private PermissionStore Store => Scope.ServiceProvider.GetRequiredService<PermissionStore>();

    private async Task<string> RoleAsync(string name, params string[] permissions) =>
        (await F.Roles(Scope).SaveAsync(Admin, null, name, permissions)).Id!;

    private async Task GrantAsync(ApplicationUser user, string roleName, params string[] permissions)
    {
        var role = await RoleAsync(roleName, permissions);
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, role, user.Id)).Succeeded);
    }

    /// <summary>The first account ("admin") is an administrator.</summary>
    private async Task<ClaimsPrincipal> MakeAdminAsync()
    {
        Assert.True(await F.IsInRoleAsync(AdminUser, Roles.Administrator));
        return Admin;
    }

    /// <summary>Runs <paramref name="action"/> as a request of <paramref name="principal"/>, so the current view applies.</summary>
    private async Task<T> AsRequestAsync<T>(ClaimsPrincipal principal, Func<IServiceProvider, Task<T>> action)
    {
        using var scope = F.Services.CreateScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext { User = principal };
        try
        {
            return await action(scope.ServiceProvider);
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }

    [Fact]
    public async Task View_as_roles_holds_exactly_the_selected_roles_and_signed_in_users()
    {
        await InitAsync();
        var admin = await MakeAdminAsync();
        var hours = await RoleAsync("Hours", Permissions.ManageOpeningHours);

        var start = await Views.StartAsRolesAsync(admin, [hours, MemberRole], persistent: true);

        Assert.Null(start.Issue);
        var view = ViewClaims.Read(start.Principal)!;
        Assert.Equal(AdminUser.Id, view.ViewerId);
        Assert.False(view.IsUserView);
        Assert.True(view.ViewerPersistent);
        Assert.Equal(["Hours", "Member"], view.RoleNames);
        var permissions = await AsRequestAsync(start.Principal!, sp => sp.GetRequiredService<PermissionStore>().GetPermissionsAsync(AdminUser.Id));
        Assert.Equal(new HashSet<string> { Permissions.ManageOpeningHours, Permissions.BookResources }, permissions);
        var roles = await AsRequestAsync(start.Principal!, sp => sp.GetRequiredService<PermissionStore>().RoleIdsOfAsync(AdminUser.Id));
        Assert.Equal(new HashSet<string> { hours, MemberRole, BuiltInRoles.SignedInUsersId }, roles);
        Assert.False(await AsRequestAsync(start.Principal!, sp => sp.GetRequiredService<PermissionStore>().IsAdministratorAsync(AdminUser.Id)));
        Assert.False(await AsRequestAsync(start.Principal!, sp => sp.GetRequiredService<PermissionStore>().HasPermissionAsync(AdminUser.Id, Permissions.ManageRoles)));
        // Other users and the viewer's own checks stay unchanged.
        Assert.True(await AsRequestAsync(start.Principal!, sp => sp.GetRequiredService<PermissionStore>().HasPermissionAsync(Assistant.Id, Permissions.ViewBookings)));
        Assert.True(await AsRequestAsync(start.Principal!, sp => sp.GetRequiredService<PermissionStore>().IsOwnAdministratorAsync(AdminUser.Id)));

        var started = (await F.EventsAsync()).Last();
        Assert.Equal(EventTypes.Authentication.ViewAsRolesStarted, started.Type);
        Assert.Equal("admin", started.ActorName);
        Assert.Equal("Hours, Member", started.Details[EventDetailKeys.Roles]);
    }

    [Fact]
    public async Task View_as_roles_needs_the_permission_and_the_roles_permissions()
    {
        await InitAsync();
        await GrantAsync(Ben, "Role checkers", Permissions.ViewAsRoles, Permissions.ManageRoleMembers, Permissions.ViewBookings);
        var readers = await RoleAsync("Readers", Permissions.ViewBookings);
        var hours = await RoleAsync("Hours", Permissions.ManageOpeningHours);
        var ben = P(Ben);

        Assert.True(await Views.MayViewAsRolesAsync(ben));
        Assert.False(await Views.MayViewAsUsersAsync(ben));
        var choices = (await Views.RoleChoicesAsync(ben)).Select(c => c.Name).ToList();
        Assert.Contains("Readers", choices);
        Assert.Contains("Member", choices);
        Assert.DoesNotContain("Hours", choices);
        Assert.DoesNotContain(Roles.Administrator, choices);
        Assert.DoesNotContain(Roles.SignedInUsers, choices);

        Assert.Equal(ViewIssues.MissingPermissions, (await Views.StartAsRolesAsync(ben, [readers, hours], false)).Issue);
        Assert.Equal(ViewIssues.AdministratorsOnly, (await Views.StartAsRolesAsync(ben, [BuiltInRoles.AdministratorId], false)).Issue);
        Assert.Equal(ViewIssues.ImplicitRole, (await Views.StartAsRolesAsync(ben, [BuiltInRoles.SignedInUsersId], false)).Issue);
        Assert.Equal(ViewIssues.NoRole, (await Views.StartAsRolesAsync(ben, [" "], false)).Issue);
        Assert.Equal(ViewIssues.RoleNotFound, (await Views.StartAsRolesAsync(ben, ["missing"], false)).Issue);
        Assert.Equal(ViewIssues.NotPermitted, (await Views.StartAsRolesAsync(P(Jdoe), [readers], false)).Issue);
        Assert.Empty(await Views.RoleChoicesAsync(P(Jdoe)));

        var start = await Views.StartAsRolesAsync(ben, [readers], false);
        Assert.Null(start.Issue);
        Assert.Equal(ViewIssues.AlreadyInView, (await Views.StartAsRolesAsync(start.Principal!, [readers], false)).Issue);
        Assert.Equal(ViewIssues.AlreadyInView, (await Views.StartAsUserAsync(start.Principal!, Jdoe.Id, false)).Issue);
        Assert.False(await Views.MayViewAsRolesAsync(start.Principal!));
    }

    [Fact]
    public async Task View_as_user_shows_the_user_and_only_within_own_permissions()
    {
        await InitAsync();
        var admin = await MakeAdminAsync();

        var start = await Views.StartAsUserAsync(admin, Anna.Id, persistent: false);

        Assert.Null(start.Issue);
        Assert.Equal(Anna.Id, start.Principal!.UserId());
        var view = ViewClaims.Read(start.Principal)!;
        Assert.True(view.IsUserView);
        Assert.Equal(Anna.Id, view.ViewedUserId);
        Assert.Equal(AdminUser.Id, view.ViewerId);
        var started = (await F.EventsAsync()).Last();
        Assert.Equal(EventTypes.Authentication.ViewAsUserStarted, started.Type);
        Assert.Equal("admin", started.ActorName);
        Assert.Equal("anna", started.SubjectName);

        Assert.Equal(ViewIssues.OwnAccount, (await Views.StartAsUserAsync(admin, AdminUser.Id, false)).Issue);
        Assert.Equal(ViewIssues.UserNotFound, (await Views.StartAsUserAsync(admin, "missing", false)).Issue);
        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().SetDeactivatedAsync(admin, Ben.Id, true)).Succeeded);
        Assert.Equal(ViewIssues.Deactivated, (await Views.StartAsUserAsync(admin, Ben.Id, false)).Issue);

        // Every permission through a custom role is not enough for an administrator; a member is viewed only with their permissions.
        await GrantAsync(Jdoe, "Everything", Permissions.All.ToArray());
        Assert.Equal(ViewIssues.AdministratorsOnly, await Views.UserViewIssueAsync(P(Jdoe), AdminUser.Id));
        Assert.Null(await Views.UserViewIssueAsync(P(Jdoe), Anna.Id));
        await GrantAsync(Anna, "Viewers", Permissions.ViewAsUsers);
        Assert.Equal(ViewIssues.MissingPermissions, await Views.UserViewIssueAsync(P(Anna), Assistant.Id));
        Assert.Equal(ViewIssues.NotPermitted, await Views.UserViewIssueAsync(P(Ben), Anna.Id));

        var found = await Views.SearchUsersAsync(P(Anna), "e");
        Assert.Empty(found);
        found = await Views.SearchUsersAsync(P(Anna), "jdoe");
        Assert.Empty(found);
        found = await Views.SearchUsersAsync(admin, "an");
        Assert.Contains(found, p => p.Id == Anna.Id);
        Assert.DoesNotContain(found, p => p.Id == Ben.Id);
        Assert.Empty(await Views.SearchUsersAsync(P(Ben), "anna"));
    }

    [Fact]
    public async Task A_view_ends_when_it_is_no_longer_allowed()
    {
        await InitAsync();
        var admin = await MakeAdminAsync();
        await GrantAsync(Ben, "Role checkers", Permissions.ViewAsRoles, Permissions.ViewAsUsers, Permissions.ManageRoleMembers, Permissions.BookResources);
        var checkers = (await F.Roles(Scope).GetAllAsync(admin)).Single(r => r.Name == "Role checkers").Id;
        var readers = await RoleAsync("Readers", Permissions.BookResources);
        var roleView = (await Views.StartAsRolesAsync(P(Ben), [readers], false)).Principal!;
        var userView = (await Views.StartAsUserAsync(admin, Anna.Id, false)).Principal!;

        Assert.Null(await Views.ValidateAsync(roleView));
        Assert.Null(await Views.ValidateAsync(userView));
        Assert.Null(await Views.ValidateAsync(Admin));

        // The viewed user gains a permission the viewer does not hold.
        Assert.True((await F.Roles(Scope).SaveAsync(admin, readers, "Readers", [Permissions.BookResources, Permissions.ManageBackups])).Succeeded);
        Assert.Equal(ViewIssues.MissingPermissions, await Views.ValidateAsync(roleView));
        Assert.True((await F.Roles(Scope).SaveAsync(admin, readers, "Readers", [Permissions.BookResources])).Succeeded);
        Assert.Null(await Views.ValidateAsync(roleView));

        // The viewer loses the view permission.
        Assert.True((await F.Roles(Scope).SaveAsync(admin, checkers, "Role checkers", [Permissions.ViewAsUsers, Permissions.ManageRoleMembers, Permissions.BookResources])).Succeeded);
        Assert.Equal(ViewIssues.NotPermitted, await Views.ValidateAsync(roleView));

        // A selected role is deleted.
        Assert.True((await F.Roles(Scope).SaveAsync(admin, checkers, "Role checkers", [Permissions.ViewAsRoles, Permissions.ManageRoleMembers, Permissions.BookResources])).Succeeded);
        Assert.True((await F.Roles(Scope).DeleteAsync(admin, readers)).Succeeded);
        Assert.Equal(ViewIssues.RoleNotFound, await Views.ValidateAsync(roleView));

        // The viewed user is deactivated; the viewer's stamp changes.
        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().SetDeactivatedAsync(admin, Anna.Id, true)).Succeeded);
        Assert.Equal(ViewIssues.Deactivated, await Views.ValidateAsync(userView));
        var users = Scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await users.UpdateSecurityStampAsync((await users.FindByIdAsync(AdminUser.Id))!);
        Assert.Equal(ViewIssues.ViewerInvalid, await Views.ValidateAsync(userView));
    }

    [Fact]
    public async Task Ending_a_view_returns_the_viewer_and_records_the_reason()
    {
        await InitAsync();
        var admin = await MakeAdminAsync();
        var userView = (await Views.StartAsUserAsync(admin, Anna.Id, false)).Principal!;
        var roleView = (await Views.StartAsRolesAsync(admin, [MemberRole], false)).Principal!;

        var viewer = await Views.EndAsync(userView, ViewEndReasons.Ended);

        Assert.Equal(AdminUser.Id, viewer!.UserId());
        Assert.Null(ViewClaims.Read(viewer));
        var ended = (await F.EventsAsync()).Last();
        Assert.Equal(EventTypes.Authentication.ViewEnded, ended.Type);
        Assert.Equal("admin", ended.ActorName);
        Assert.Equal("anna", ended.SubjectName);
        Assert.Equal(ViewEndReasons.Ended, ended.Details[EventDetailKeys.Reason]);
        Assert.Same(admin, await Views.EndAsync(admin, ViewEndReasons.Ended));

        var users = Scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await users.UpdateSecurityStampAsync((await users.FindByIdAsync(AdminUser.Id))!);
        Assert.Null(await Views.EndAsync(roleView, ViewEndReasons.NoLongerAllowed));
        ended = (await F.EventsAsync()).Last();
        Assert.Equal("Member", ended.Details[EventDetailKeys.Roles]);
        Assert.Equal(ViewEndReasons.NoLongerAllowed, ended.Details[EventDetailKeys.Reason]);
    }

    [Fact]
    public void Claims_carry_the_view()
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "viewer")], "Test");
        ViewClaims.Add(identity, "viewer", "stamp", true, [("r1", "Role 1")]);

        var view = ViewClaims.Read(new ClaimsPrincipal(identity))!;
        Assert.Equal(["r1"], view.RoleIds);
        Assert.Equal(["Role 1"], view.RoleNames);
        Assert.Equal("stamp", view.ViewerStamp);
        Assert.True(view.ViewerPersistent);
        Assert.False(view.IsUserView);
        var user = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "anna")], "Test");
        ViewClaims.Add(user, "viewer", null, false, []);
        Assert.Equal("anna", ViewClaims.Read(new ClaimsPrincipal(user))!.ViewedUserId);
        Assert.Null(ViewClaims.Read(new ClaimsPrincipal()));
    }

    [Fact]
    public async Task A_view_holds_only_roles_the_viewer_could_hold()
    {
        await InitAsync();
        await GrantAsync(Ben, "Role checkers", Permissions.ViewAsRoles, Permissions.ViewAsUsers, Permissions.BookResources);
        var laser = await RoleAsync("Laser");
        var ben = P(Ben);

        // Not a member and may not add members: the role is neither offered nor accepted, nor a user who holds it.
        Assert.DoesNotContain("Laser", (await Views.RoleChoicesAsync(ben)).Select(c => c.Name));
        Assert.Equal(ViewIssues.NotMember, (await Views.StartAsRolesAsync(ben, [laser], false)).Issue);
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, laser, Anna.Id)).Succeeded);
        Assert.Equal(ViewIssues.NotMember, (await Views.StartAsUserAsync(ben, Anna.Id, false)).Issue);

        // As a member.
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, laser, Ben.Id)).Succeeded);
        Assert.Contains("Laser", (await Views.RoleChoicesAsync(ben)).Select(c => c.Name));
        var view = (await Views.StartAsRolesAsync(ben, [laser], false)).Principal!;
        Assert.Null(await Views.ValidateAsync(view));
        Assert.Null((await Views.StartAsUserAsync(ben, Anna.Id, false)).Issue);

        // Membership removed during the view.
        Assert.True((await F.Roles(Scope).RemoveMemberAsync(Admin, laser, Ben.Id)).Succeeded);
        Assert.Equal(ViewIssues.NotMember, await Views.ValidateAsync(view));
    }
}
