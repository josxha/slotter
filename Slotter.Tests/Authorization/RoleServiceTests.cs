using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Tests.Authorization;

public sealed class RoleServiceTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;
    private readonly RoleService _roles;
    private ApplicationUser _admin = null!;

    public RoleServiceTests()
    {
        _scope = _f.Services.CreateScope();
        _roles = _f.Roles(_scope);
    }

    public void Dispose()
    {
        _scope.Dispose();
        _f.Dispose();
    }

    private System.Security.Claims.ClaimsPrincipal Admin => AccessControlFixture.Principal(_admin);

    private async Task InitAsync() => _admin = await _f.CreateUserAsync("admin", "Ada", "Admin", "admin@example.org");

    private async Task<string> CreateAsync(string name, params string[] permissions)
    {
        var result = await _roles.SaveAsync(Admin, null, name, permissions);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors));
        return result.Id!;
    }

    [Fact]
    public async Task Create_role_with_permission()
    {
        await InitAsync();
        var id = await CreateAsync("  Student assistant ", Permissions.ManageOpeningHours);
        var role = await _roles.GetAsync(Admin, id);
        Assert.Equal("Student assistant", role!.Name);
        Assert.Equal([Permissions.ManageOpeningHours], role.Permissions);
        Assert.False(role.IsBuiltIn);
    }

    [Theory]
    [InlineData("student assistant")]
    [InlineData("STUDENT ASSISTANT ")]
    public async Task Duplicate_name_rejected_on_create(string name)
    {
        await InitAsync();
        await CreateAsync("Student assistant");
        Assert.Equal([RoleIssueCodes.NameInUse], (await _roles.SaveAsync(Admin, null, name, [])).Errors);
    }

    [Fact]
    public async Task Duplicate_name_rejected_on_rename()
    {
        await InitAsync();
        await CreateAsync("Student assistant");
        var other = await CreateAsync("Staff");
        Assert.Equal([RoleIssueCodes.NameInUse], (await _roles.SaveAsync(Admin, other, "student assistant", [])).Errors);
        Assert.Equal([RoleIssueCodes.NameInUse], (await _roles.SaveAsync(Admin, other, "administrator", [])).Errors);
    }

    [Fact]
    public async Task Rename_keeps_own_name_case_change()
    {
        await InitAsync();
        var id = await CreateAsync("staff");
        Assert.True((await _roles.SaveAsync(Admin, id, "Staff", [])).Succeeded);
        Assert.Equal("Staff", (await _roles.GetAsync(Admin, id))!.Name);
    }

    [Fact]
    public async Task Empty_name_rejected()
    {
        await InitAsync();
        Assert.Equal([RoleIssueCodes.NameRequired], (await _roles.SaveAsync(Admin, null, "  ", [])).Errors);
    }

    [Fact]
    public async Task Update_replaces_permissions_and_ignores_unknown()
    {
        await InitAsync();
        var id = await CreateAsync("Staff", Permissions.ManageOpeningHours);
        Assert.True((await _roles.SaveAsync(Admin, id, "Staff", [Permissions.ManageRoles, "Unknown"])).Succeeded);
        Assert.Equal([Permissions.ManageRoles], (await _roles.GetAsync(Admin, id))!.Permissions);
    }

    [Fact]
    public async Task Administrator_cannot_be_changed_or_deleted()
    {
        await InitAsync();
        var adminRole = await _f.AdministratorRoleIdAsync();
        Assert.Equal([RoleIssueCodes.BuiltInRole], (await _roles.SaveAsync(Admin, adminRole, "Admins", [])).Errors);
        Assert.Equal([RoleIssueCodes.BuiltInRole], (await _roles.DeleteAsync(Admin, adminRole)).Errors);
        var role = await _roles.GetAsync(Admin, adminRole);
        Assert.Equal("Administrator", role!.Name);
        Assert.True(role.IsBuiltIn);
        Assert.Equal(Permissions.All, role.Permissions);
    }

    [Fact]
    public async Task List_puts_built_in_roles_first_then_by_name()
    {
        await InitAsync();
        await CreateAsync("Student assistant", Permissions.ManageOpeningHours);
        await CreateAsync("Lab staff");
        var list = await _roles.GetAllAsync(Admin);
        Assert.Equal(["Administrator", "Signed-in users", "Lab staff", "Student assistant"], list.Select(r => r.Name));
        Assert.Equal((1, true, false), (list[0].MemberCount, list[0].HoldsAllPermissions, list[0].ImplicitMembers));
        Assert.Equal(Permissions.All, list[0].Permissions);
        Assert.Equal((true, false, true), (list[1].IsBuiltIn, list[1].HoldsAllPermissions, list[1].ImplicitMembers));
        Assert.Empty(list[1].Permissions);
        Assert.Equal([Permissions.ManageOpeningHours], list[3].Permissions);
    }

    [Fact]
    public async Task Delete_role_removes_assignments_and_keeps_other_roles()
    {
        await InitAsync();
        var jdoe = await _f.CreateUserAsync("jdoe");
        var anna = await _f.CreateUserAsync("anna");
        var assistant = await CreateAsync("Student assistant", Permissions.ManageOpeningHours);
        var staff = await CreateAsync("Staff");
        await _roles.AddMemberAsync(Admin, assistant, jdoe.Id);
        await _roles.AddMemberAsync(Admin, assistant, anna.Id);
        await _roles.AddMemberAsync(Admin, staff, jdoe.Id);

        Assert.True((await _roles.DeleteAsync(Admin, assistant)).Succeeded);

        Assert.Null(await _roles.GetAsync(Admin, assistant));
        Assert.False(await _f.IsInRoleAsync(jdoe, "Student assistant"));
        Assert.False(await _f.IsInRoleAsync(anna, "Student assistant"));
        Assert.True(await _f.IsInRoleAsync(jdoe, "Staff"));
    }

    [Fact]
    public async Task Add_and_remove_member()
    {
        await InitAsync();
        var jdoe = await _f.CreateUserAsync("jdoe", "Jane", "Doe");
        var id = await CreateAsync("Staff");
        Assert.True((await _roles.AddMemberAsync(Admin, id, jdoe.Id)).Succeeded);
        Assert.Equal([RoleIssueCodes.AlreadyMember], (await _roles.AddMemberAsync(Admin, id, jdoe.Id)).Errors);
        var member = Assert.Single((await _roles.MembersAsync(Admin, id, null, 0)).Items);
        Assert.Equal(("jdoe", "Jane Doe"), (member.UserName, member.FullName));

        Assert.True((await _roles.RemoveMemberAsync(Admin, id, jdoe.Id)).Succeeded);
        Assert.Empty((await _roles.MembersAsync(Admin, id, null, 0)).Items);
    }

    [Fact]
    public async Task Unknown_user_or_role_rejected()
    {
        await InitAsync();
        var id = await CreateAsync("Staff");
        Assert.Equal([RoleIssueCodes.UserNotFound], (await _roles.AddMemberAsync(Admin, id, "missing")).Errors);
        Assert.Equal([RoleIssueCodes.RoleNotFound], (await _roles.AddMemberAsync(Admin, "missing", _admin.Id)).Errors);
        Assert.Equal([RoleIssueCodes.RoleNotFound], (await _roles.SaveAsync(Admin, "missing", "X", [])).Errors);
        Assert.Equal([RoleIssueCodes.RoleNotFound], (await _roles.DeleteAsync(Admin, "missing")).Errors);
    }

    [Fact]
    public async Task Last_administrator_cannot_be_removed()
    {
        await InitAsync();
        var adminRole = await _f.AdministratorRoleIdAsync();
        Assert.Equal([RoleIssueCodes.LastAdministrator], (await _roles.RemoveMemberAsync(Admin, adminRole, _admin.Id)).Errors);
        Assert.True(await _f.IsInRoleAsync(_admin, Roles.Administrator));
    }

    [Fact]
    public async Task One_of_two_administrators_can_remove_themselves()
    {
        await InitAsync();
        var anna = await _f.CreateUserAsync("anna");
        var adminRole = await _f.AdministratorRoleIdAsync();
        await _roles.AddMemberAsync(Admin, adminRole, anna.Id);

        Assert.True((await _roles.RemoveMemberAsync(Admin, adminRole, _admin.Id)).Succeeded);
        Assert.False(await _f.IsInRoleAsync(_admin, Roles.Administrator));
        Assert.True(await _f.IsInRoleAsync(anna, Roles.Administrator));
    }

    [Fact]
    public async Task Changes_require_manage_roles()
    {
        await InitAsync();
        var jdoe = await _f.CreateUserAsync("jdoe");
        var actor = AccessControlFixture.Principal(jdoe);
        var id = await CreateAsync("Staff");
        Assert.Equal([RoleIssueCodes.NotPermitted], (await _roles.SaveAsync(actor, null, "X", [])).Errors);
        Assert.Equal([RoleIssueCodes.NotPermitted], (await _roles.SaveAsync(actor, id, "X", [])).Errors);
        Assert.Equal([RoleIssueCodes.NotPermitted], (await _roles.DeleteAsync(actor, id)).Errors);
        Assert.Equal([RoleIssueCodes.NotPermitted], (await _roles.AddMemberAsync(actor, id, jdoe.Id)).Errors);
        Assert.Equal([RoleIssueCodes.NotPermitted], (await _roles.RemoveMemberAsync(actor, id, jdoe.Id)).Errors);
    }

    [Theory]
    [InlineData("jane doe")]
    [InlineData("DOE")]
    [InlineData("jdo")]
    [InlineData("jane@exa")]
    public async Task Search_matches_user_name_names_and_email(string term)
    {
        await InitAsync();
        await _f.CreateUserAsync("jdoe", "Jane", "Doe", "jane@example.org");
        await _f.CreateUserAsync("anna", "Anna", "Berg", "anna@example.org");
        var id = await CreateAsync("Staff");
        var result = Assert.Single(await _roles.SearchUsersAsync(Admin, id, term));
        Assert.Equal("jdoe", result.UserName);
    }

    [Fact]
    public async Task Search_excludes_members_and_short_terms()
    {
        await InitAsync();
        var jdoe = await _f.CreateUserAsync("jdoe", "Jane", "Doe");
        var id = await CreateAsync("Staff");
        await _roles.AddMemberAsync(Admin, id, jdoe.Id);
        Assert.Empty(await _roles.SearchUsersAsync(Admin, id, "jane"));
        Assert.Empty(await _roles.SearchUsersAsync(Admin, id, "a"));
    }

    [Fact]
    public async Task Changes_are_recorded_as_events()
    {
        await InitAsync();
        var jdoe = await _f.CreateUserAsync("jdoe");
        var id = await CreateAsync("Student assistant", Permissions.ManageOpeningHours);
        await _roles.SaveAsync(Admin, id, "Assistants", [Permissions.ManageRoles]);
        await _roles.AddMemberAsync(Admin, id, jdoe.Id);
        await _roles.RemoveMemberAsync(Admin, id, jdoe.Id);
        await _roles.DeleteAsync(Admin, id);

        var events = (await _f.EventsAsync()).Where(e => e.Category == EventCategory.Roles).ToList();
        Assert.Equal(
            [EventTypes.Roles.Created, EventTypes.Roles.Renamed, EventTypes.Roles.PermissionsChanged,
                EventTypes.Roles.MemberAdded, EventTypes.Roles.MemberRemoved, EventTypes.Roles.Deleted],
            events.Select(e => e.Type));
        Assert.All(events, e => Assert.Equal(("admin", _admin.Id), (e.ActorName, e.ActorUserId)));
        Assert.Equal(Permissions.ManageOpeningHours, events[0].Details[EventDetailKeys.Permissions]);
        Assert.Equal("Student assistant", events[1].Details[EventDetailKeys.OldName]);
        Assert.Equal(("Assistants", Permissions.ManageRoles, Permissions.ManageOpeningHours),
            (events[2].SubjectName, events[2].Details[EventDetailKeys.AddedPermissions], events[2].Details[EventDetailKeys.RemovedPermissions]));
        Assert.Equal((SubjectTypes.User, jdoe.Id, "jdoe", "Assistants"),
            (events[3].SubjectType, events[3].SubjectId, events[3].SubjectName, events[3].Details[EventDetailKeys.Role]));
        Assert.Equal(("jdoe", "Assistants"), (events[4].SubjectName, events[4].Details[EventDetailKeys.Role]));
        Assert.Equal((SubjectTypes.Role, id, "0"), (events[5].SubjectType, events[5].SubjectId, events[5].Details[EventDetailKeys.Members]));
    }

    [Fact]
    public async Task Rejected_change_is_not_recorded()
    {
        await InitAsync();
        Assert.False((await _roles.SaveAsync(Admin, null, "", [])).Succeeded);
        Assert.DoesNotContain(await _f.EventsAsync(), e => e.Category == EventCategory.Roles);
    }

    [Fact]
    public async Task Reads_require_manage_roles()
    {
        await InitAsync();
        var jdoe = await _f.CreateUserAsync("jdoe", "Jane", "Doe");
        var actor = AccessControlFixture.Principal(jdoe);
        var id = await CreateAsync("Staff");
        Assert.Empty(await _roles.GetAllAsync(actor));
        Assert.Null(await _roles.GetAsync(actor, id));
        Assert.Empty(await _roles.SearchUsersAsync(actor, id, "admin"));
    }

    [Theory]
    [InlineData("özd")]
    [InlineData("ÖZD")]
    [InlineData("ülker")]
    [InlineData("özdemir@")]
    public async Task Search_folds_umlauts(string term)
    {
        await InitAsync();
        await _f.CreateUserAsync("oezdemir", "Ülker", "Özdemir", "özdemir@example.org");
        var id = await CreateAsync("Staff");
        Assert.Equal("oezdemir", Assert.Single(await _roles.SearchUsersAsync(Admin, id, term)).UserName);
    }

    [Fact]
    public async Task Members_are_paged_by_user_name()
    {
        await InitAsync();
        var id = await CreateAsync("Basic access");
        for (var i = 60; i >= 1; i--)
        {
            var user = await _f.CreateUserAsync($"user{i:00}");
            Assert.True((await _roles.AddMemberAsync(Admin, id, user.Id)).Succeeded);
        }

        var first = await _roles.MembersAsync(Admin, id, null, 0);
        Assert.Equal(60, first.Total);
        Assert.Equal(RoleService.MemberPageSize, first.Items.Count);
        Assert.Equal("user01", first.Items[0].UserName);
        Assert.Equal("user01", (await _roles.MembersAsync(Admin, id, null, -1)).Items[0].UserName);
        var last = await _roles.MembersAsync(Admin, id, null, 2);
        Assert.Equal(["user51", "user52", "user53", "user54", "user55", "user56", "user57", "user58", "user59", "user60"], last.Items.Select(m => m.UserName));
    }

    [Theory]
    [InlineData("jane doe")]
    [InlineData("JDOE")]
    [InlineData("jane@")]
    [InlineData("özdemir")]
    public async Task Member_search_matches_name_and_email(string term)
    {
        await InitAsync();
        var id = await CreateAsync("Staff");
        var expected = term == "özdemir"
            ? await _f.CreateUserAsync("oezdemir", "Ülker", "Özdemir")
            : await _f.CreateUserAsync("jdoe", "Jane", "Doe", "jane@example.org");
        var other = await _f.CreateUserAsync("anna", "Anna", "Berg", "anna@example.org");
        var outsider = await _f.CreateUserAsync("jane", "Jane", "Doe", "jane@example.net");
        await _roles.AddMemberAsync(Admin, id, expected.Id);
        await _roles.AddMemberAsync(Admin, id, other.Id);

        var page = await _roles.MembersAsync(Admin, id, term, 0);
        Assert.Equal(expected.UserName, Assert.Single(page.Items).UserName);
        Assert.Equal(1, page.Total);
        Assert.NotEqual(outsider.Id, page.Items[0].UserId);
    }

    [Fact]
    public async Task Members_need_manage_roles()
    {
        await InitAsync();
        var id = await CreateAsync("Staff");
        await _roles.AddMemberAsync(Admin, id, _admin.Id);
        var jdoe = await _f.CreateUserAsync("jdoe");
        Assert.Equal(0, (await _roles.MembersAsync(AccessControlFixture.Principal(jdoe), id, null, 0)).Total);
    }

    [Fact]
    public async Task Manage_roles_holder_cannot_change_administrator_members()
    {
        await InitAsync();
        var jdoe = await _f.CreateUserAsync("jdoe");
        var managers = await CreateAsync("Role managers", Permissions.ManageRoles, Permissions.ManageRoleMembers);
        await _roles.AddMemberAsync(Admin, managers, jdoe.Id);
        var actor = AccessControlFixture.Principal(jdoe);
        var adminRole = await _f.AdministratorRoleIdAsync();

        Assert.Equal([RoleIssueCodes.AdministratorsOnly], (await _roles.AddMemberAsync(actor, adminRole, jdoe.Id)).Errors);
        Assert.Equal([RoleIssueCodes.AdministratorsOnly], (await _roles.RemoveMemberAsync(actor, adminRole, _admin.Id)).Errors);
        Assert.False(await _f.IsInRoleAsync(jdoe, Roles.Administrator));
        Assert.True(await _f.IsInRoleAsync(_admin, Roles.Administrator));
        Assert.False(await _roles.IsAdministratorAsync(actor));

        // Other roles stay manageable.
        Assert.True((await _roles.AddMemberAsync(actor, managers, _admin.Id)).Succeeded);
    }

    [Fact]
    public async Task Administrator_can_change_administrator_members()
    {
        await InitAsync();
        var anna = await _f.CreateUserAsync("anna");
        var adminRole = await _f.AdministratorRoleIdAsync();
        Assert.True((await _roles.AddMemberAsync(Admin, adminRole, anna.Id)).Succeeded);
        Assert.True(await _roles.IsAdministratorAsync(Admin));
    }

    [Fact]
    public async Task Signed_in_users_permissions_can_be_changed_but_not_its_name()
    {
        await InitAsync();
        var id = BuiltInRoles.SignedInUsersId;
        Assert.True((await _roles.SaveAsync(Admin, id, "Signed-in users", [Permissions.BookResources])).Succeeded);
        var role = await _roles.GetAsync(Admin, id);
        Assert.Equal(("Signed-in users", true, true, false), (role!.Name, role.IsBuiltIn, role.ImplicitMembers, role.HoldsAllPermissions));
        Assert.Equal([Permissions.BookResources], role.Permissions);
        Assert.Equal([RoleIssueCodes.BuiltInRole], (await _roles.SaveAsync(Admin, id, "Everyone", [])).Errors);
        Assert.Equal([RoleIssueCodes.BuiltInRole], (await _roles.DeleteAsync(Admin, id)).Errors);
    }

    [Fact]
    public async Task Signed_in_users_permission_change_requires_holding_the_permission()
    {
        await InitAsync();
        var manager = await _f.CreateUserAsync("manager");
        var managers = await CreateAsync("Role managers", Permissions.ManageRoles);
        Assert.True((await _roles.AddMemberAsync(Admin, managers, manager.Id)).Succeeded);
        Assert.Equal([RoleIssueCodes.MissingPermissions],
            (await _roles.SaveAsync(AccessControlFixture.Principal(manager), BuiltInRoles.SignedInUsersId, "Signed-in users", [Permissions.ManageUsers])).Errors);
    }

    [Fact]
    public async Task Signed_in_users_members_cannot_be_listed_or_changed()
    {
        await InitAsync();
        var jdoe = await _f.CreateUserAsync("jdoe");
        var id = BuiltInRoles.SignedInUsersId;
        Assert.Equal([RoleIssueCodes.ImplicitMembers], (await _roles.AddMemberAsync(Admin, id, jdoe.Id)).Errors);
        Assert.Equal([RoleIssueCodes.ImplicitMembers], (await _roles.RemoveMemberAsync(Admin, id, jdoe.Id)).Errors);
        Assert.Equal(RoleIssueCodes.ImplicitMembers, await _roles.MemberChangeIssueAsync(Admin, id));
        Assert.DoesNotContain(id, await _roles.ChangeableRoleIdsAsync(Admin));
        Assert.Equal(0, (await _roles.MembersAsync(Admin, id, null, 0)).Total);
        Assert.Empty(await _roles.SearchUsersAsync(Admin, id, "jdoe"));
    }

    [Fact]
    public async Task Every_user_holds_the_permissions_of_signed_in_users()
    {
        await InitAsync();
        var jdoe = await _f.CreateUserAsync("jdoe");
        var store = _scope.ServiceProvider.GetRequiredService<PermissionStore>();
        Assert.Empty(await store.GetPermissionsAsync(jdoe.Id));
        Assert.False(await store.HasPermissionAsync(jdoe.Id, Permissions.BookResources));

        Assert.True((await _roles.SaveAsync(Admin, BuiltInRoles.SignedInUsersId, "Signed-in users", [Permissions.BookResources])).Succeeded);
        var staff = await CreateAsync("Staff", Permissions.ViewBookings);
        Assert.True((await _roles.AddMemberAsync(Admin, staff, jdoe.Id)).Succeeded);

        Assert.True(await store.HasPermissionAsync(jdoe.Id, Permissions.BookResources));
        Assert.Equal([Permissions.BookResources, Permissions.ViewBookings], (await store.GetPermissionsAsync(jdoe.Id)).Order());
        Assert.Equal(Permissions.All.Order(), (await store.GetPermissionsAsync(_admin.Id)).Order());
        Assert.False(await store.IsAdministratorAsync(jdoe.Id));

        // No account, no implicit role.
        foreach (var nobody in new[] { "", "missing" })
        {
            Assert.False(await store.HasPermissionAsync(nobody, Permissions.BookResources));
            Assert.Empty(await store.GetPermissionsAsync(nobody));
        }
    }
}
