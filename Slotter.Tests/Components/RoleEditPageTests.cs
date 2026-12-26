using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Identity;
using Slotter.Authorization;
using Slotter.Components.Pages.Roles;

namespace Slotter.Tests.Components;

/// <summary>The role form: permissions, copy, built-in and foreign roles (role-management-ui).</summary>
public sealed class RoleEditPageTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        // The first account becomes administrator; the signed-in user is the second.
        _root = Slotter.Tests.Authorization.AccessControlFixture.Principal(await App.CreateUserAsync("root"));
        await SignInAsync("staff-admin", Permissions.ManageRoles, Permissions.ManageRoleMembers, Permissions.ManageUsers, Permissions.BookResources);
    }

    private System.Security.Claims.ClaimsPrincipal _root = default!;

    private async Task<string> RoleAsync(string name, params string[] permissions)
    {
        var result = await WithAsync<RoleService, RoleResult>(s => s.SaveAsync(_root, null, name, permissions));
        Assert.True(result.Succeeded);
        return result.Id!;
    }

    private Task<RoleDetails?> FindAsync(string id) => WithAsync<RoleService, RoleDetails?>(s => s.GetAsync(User, id));

    private IRenderedComponent<RoleEdit> Render(string? id = null)
    {
        var page = RenderPage<RoleEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        return page;
    }

    private static Task CheckAsync(IRenderedComponent<RoleEdit> page, string label, bool on) =>
        page.InvokeAsync(() => page.FindAll("label.mud-checkbox").Single(l => l.TextContent.Trim() == label).QuerySelector("input")!
            .ChangeAsync(new() { Value = on }));

    [Fact]
    public async Task Edit_removes_a_permission()
    {
        var id = await RoleAsync("Staff", Permissions.ManageUsers, Permissions.BookResources);
        var page = Render(id);

        await CheckAsync(page, "Manage users", false);
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/roles", Navigation.Uri));
        Assert.Contains("Role \"Staff\" saved.", StatusMessages());
        Assert.Equal([Permissions.BookResources], (await FindAsync(id))!.Permissions);
    }

    [Fact]
    public async Task Used_name_is_marked()
    {
        await RoleAsync("Staff");
        var page = Render();
        await FillAsync(page, "Name", "Staff");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll(".mud-input-error")));
        Assert.DoesNotContain("/roles", Navigation.Uri);
    }

    [Fact]
    public async Task Copy_leaves_out_permissions_the_actor_does_not_hold()
    {
        var id = await RoleAsync("Lab staff", Permissions.ManageEvents, Permissions.BookResources);
        Navigation.NavigateTo($"roles/new?copy={id}");

        var page = Render();

        Assert.Contains("Permissions of the original role that you do not hold were not copied.", page.Markup);
        Assert.Equal("Lab staff (copy)", Field(page, "Name").GetAttribute("value"));
    }

    [Fact]
    public async Task Role_with_foreign_permissions_is_read_only()
    {
        var id = await RoleAsync("Planners", Permissions.ManageEvents);

        var page = Render(id);

        Assert.Contains("This role has permissions you do not hold.", page.Markup);
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Trim() == "Save");
    }

    [Fact]
    public async Task Administrator_role_is_built_in()
    {
        var administrator = await WithAsync<RoleManager<IdentityRole>, IdentityRole?>(r => r.FindByNameAsync("Administrator"));

        var page = Render(administrator!.Id);

        Assert.Contains("The role Administrator holds all permissions.", page.Markup);
        Assert.Contains("Only administrators can change the members of this role.", page.Markup);
    }

    [Fact]
    public async Task Member_manager_changes_members_but_not_the_role()
    {
        var id = await RoleAsync("Staff", Permissions.BookResources);
        await SignInAsync("members-only", Permissions.ManageRoleMembers, Permissions.BookResources);

        var page = Render(id);

        Assert.Contains("Only users with \"Manage roles\" can change name and permissions.", page.Markup);
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Trim() == "Save");
        Assert.NotEmpty(page.FindAll("input[type='checkbox'][disabled]"));
        Field(page, "Add user");

        var list = RenderPage<RoleList>();
        list.WaitForAssertion(() => Assert.Contains("Staff", list.Markup));
        Assert.DoesNotContain("New role", list.Markup);
        Assert.Empty(list.FindAll("button[aria-label='Delete']"));
    }

    [Fact]
    public async Task Member_manager_cannot_open_the_new_role_form()
    {
        var id = await RoleAsync("Staff", Permissions.BookResources);
        await SignInAsync("members-only", Permissions.ManageRoleMembers, Permissions.BookResources);

        Navigation.NavigateTo($"roles/new?copy={id}");

        var page = RenderPage<RoleEdit>(p => p.Add(x => x.Id, (string?)null));

        page.WaitForAssertion(() => Assert.EndsWith("/account/access-denied", Navigation.Uri));
    }

    [Fact]
    public async Task Role_manager_without_member_permission_sees_members_only()
    {
        var id = await RoleAsync("Staff", Permissions.BookResources);
        await SignInAsync("roles-only", Permissions.ManageRoles, Permissions.BookResources);

        var page = Render(id);

        Assert.Contains("Only users with \"Manage role members\" can change the members.", page.Markup);
        Assert.DoesNotContain("Add user", page.Markup);
    }

    [Fact]
    public async Task Signed_in_users_role_changes_permissions_but_not_name_or_members()
    {
        var page = Render(BuiltInRoles.SignedInUsersId);

        Assert.True(Field(page, "Name").HasAttribute("disabled"));
        Assert.Contains("This role is built in. Its name cannot be changed.", page.Markup);
        Assert.Contains("Every signed-in user holds this role. Members cannot be added or removed.", page.Markup);
        Assert.Empty(page.FindAll("[data-testid=role-members]"));

        await CheckAsync(page, "Book resources", true);
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/roles", Navigation.Uri));
        Assert.Equal([Permissions.BookResources], (await FindAsync(BuiltInRoles.SignedInUsersId))!.Permissions);
    }

    private Task<int> MemberCountAsync(string id) =>
        WithAsync<RoleService, int>(async s => (await s.MembersAsync(_root, id, null, 0)).Total);

    private static Task NextPageAsync<TComponent>(IRenderedComponent<TComponent> page) where TComponent : IComponent =>
        page.InvokeAsync(() => page.FindAll("button").Single(b => b.GetAttribute("aria-label")?.Contains("Next", StringComparison.OrdinalIgnoreCase) == true)
            .ClickAsync(new MouseEventArgs()));

    [Fact]
    public async Task Member_is_added_by_search_and_removed_after_confirmation()
    {
        var id = await RoleAsync("Staff", Permissions.BookResources);
        await App.CreateUserAsync("carl");
        var page = Render(id);

        await TypeAsync(page, "Add user", "carl");
        var popovers = Popovers!;
        popovers.WaitForAssertion(() => Assert.Contains(popovers.FindAll(".mud-list-item"), i => i.TextContent.Contains("carl")));
        await popovers.InvokeAsync(() => popovers.FindAll(".mud-list-item").First(i => i.TextContent.Contains("carl")).ClickAsync(new MouseEventArgs()));

        await EventuallyAsync(async () => await MemberCountAsync(id) == 1);
        page.WaitForAssertion(() => Assert.Contains("carl", page.Find("[data-testid='role-members']").TextContent));

        _ = ClickAsync(page, "Remove");
        await AnswerDialogAsync("Remove");

        await EventuallyAsync(async () => await MemberCountAsync(id) == 0);
        page.WaitForAssertion(() => Assert.Contains("No members.", page.Markup));
    }

    [Fact]
    public async Task Changed_member_search_starts_on_the_first_page()
    {
        var id = await RoleAsync("Staff", Permissions.BookResources);
        for (var i = 0; i < RoleService.MemberPageSize + 1; i++)
        {
            var user = await App.CreateUserAsync($"member{i:00}");
            Assert.True((await WithAsync<RoleService, RoleResult>(s => s.AddMemberAsync(_root, id, user.Id))).Succeeded);
        }

        var page = Render(id);
        var grid = () => page.Find("[data-testid='role-members']").TextContent;
        page.WaitForAssertion(() => Assert.Contains("member00", grid()));
        await NextPageAsync(page);
        page.WaitForAssertion(() => Assert.Contains("member25", grid()));

        await TypeAsync(page, "Search members", "member1");

        page.WaitForAssertion(() => Assert.Contains("member10", grid()));
        Assert.DoesNotContain("member25", grid());

        await TypeAsync(page, "Search members", "member2");

        page.WaitForAssertion(() => Assert.Contains("member25", grid()));
        Assert.DoesNotContain("member10", grid());

        await TypeAsync(page, "Search members", "nobody");

        page.WaitForAssertion(() => Assert.Contains("No matching users.", grid()));
    }

    [Fact]
    public void Unknown_role_shows_not_found()
    {
        var page = RenderPage<RoleEdit>(p => p.Add(x => x.Id, "missing"));

        page.WaitForAssertion(() => Assert.Contains("Role not found.", page.Markup));
    }
}
