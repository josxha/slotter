using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Bunit;
using Slotter.Authorization;
using Slotter.Components.Pages.Roles;

namespace Slotter.Tests.Components;

/// <summary>The role list: built-in roles first, without delete or copy (role-management-ui); "View as" (view-as-ui).</summary>
public sealed class RoleListPageTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        var root = Slotter.Tests.Authorization.AccessControlFixture.Principal(await App.CreateUserAsync("root"));
        Assert.True((await WithAsync<RoleService, RoleResult>(s => s.SaveAsync(root, BuiltInRoles.SignedInUsersId, Roles.SignedInUsers,
            [Permissions.BookResources]))).Succeeded);
        Assert.True((await WithAsync<RoleService, RoleResult>(s => s.SaveAsync(root, null, "Lab staff", []))).Succeeded);
        await SignInAsync("staff-admin", Permissions.ManageRoles, Permissions.BookResources);
    }

    [Fact]
    public void Signed_in_users_is_listed_second_without_member_count_or_delete()
    {
        var page = RenderPage<RoleList>();
        page.WaitForElement("tbody tr");

        var rows = page.FindAll("tbody tr");
        // Roles of the test accounts follow.
        Assert.Equal(["Administrator", "Signed-in users", "Lab staff"], rows.Take(3).Select(r => r.QuerySelector("a")!.TextContent.Trim()));
        var cells = rows[1].QuerySelectorAll("td").Select(c => c.TextContent.Trim()).ToList();
        Assert.Equal("All signed-in users", cells[1]);
        Assert.Equal("Book resources", cells[2]);
        Assert.Null(rows[1].QuerySelector("[aria-label=Delete]"));
        Assert.NotNull(rows[2].QuerySelector("[aria-label=Delete]"));
    }

    [Fact]
    public void View_as_is_offered_only_with_its_permission()
    {
        var page = RenderPage<RoleList>();
        page.WaitForElement("tbody tr");
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Trim() == "View as");
    }

    [Fact]
    public async Task View_as_opens_the_role_selection()
    {
        await SignInAsync("viewer", Permissions.ManageRoles, Permissions.ManageRoleMembers, Permissions.ViewAsRoles, Permissions.ViewAsUsers);
        // In the app the layout cascades the authentication state to the dialog provider too.
        Context.Services.AddCascadingValue(_ => Task.FromResult(new AuthenticationState(User)));
        var page = RenderPage<RoleList>();

        page.WaitForElement("tbody tr");
        await page.FindAll("button").Single(b => b.TextContent.Trim() == "View as").ClickAsync(new());

        Dialogs!.WaitForElement("[data-testid=view-as-roles]");
        Assert.Contains("Lab staff", Dialogs.Markup);
        Assert.Empty(Dialogs.FindAll("[data-testid=view-as-user]"));
    }
}
