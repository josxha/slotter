using Bunit;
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
        await SignInAsync("staff-admin", Permissions.ManageRoles, Permissions.ManageUsers, Permissions.BookResources);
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
        Assert.Contains("Role \"Staff\" saved.", Snackbars());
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
    public void Unknown_role_shows_not_found()
    {
        var page = RenderPage<RoleEdit>(p => p.Add(x => x.Id, "missing"));

        page.WaitForAssertion(() => Assert.Contains("Role not found.", page.Markup));
    }
}
