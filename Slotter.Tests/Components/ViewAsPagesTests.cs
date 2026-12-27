using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Components.Layout;
using Slotter.Components.Pages.ViewAs;
using Slotter.ViewAs;

namespace Slotter.Tests.Components;

/// <summary>The view-as page and the view banner in an interactive render (view-as-ui).</summary>
public sealed class ViewAsPagesTests : PageTestContext
{
    private sealed class FixedState(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(user));

        public void Change() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    [Fact]
    public async Task Selected_roles_and_the_chosen_user_go_into_the_forms()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        await App.CreateUserAsync("jdoe", Permissions.BookResources);
        var page = RenderPage<ViewAsPage>();
        page.WaitForElement("[data-testid='view-as-roles']");
        var start = () => page.FindAll("button").Single(b => b.TextContent.Trim() == "View as roles");
        Assert.True(start().HasAttribute("disabled"));

        await ChooseAsync(page, "jdoe-role");

        page.WaitForAssertion(() => Assert.False(start().HasAttribute("disabled")));
        Assert.Single(page.FindAll("input[name='roleIds']"));
        await ChooseAsync(page, "jdoe-role");
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("input[name='roleIds']")));

        await TypeAsync(page, "User", "jdo");
        Popovers!.WaitForAssertion(() => Assert.Contains(Popovers.FindAll(".mud-list-item"), i => i.TextContent.Contains("jdoe")));
        await Popovers.InvokeAsync(() => Popovers.FindAll(".mud-list-item").First(i => i.TextContent.Contains("jdoe")).Click());
        page.WaitForAssertion(() => Assert.False(string.IsNullOrEmpty(page.Find("input[name='userId']").GetAttribute("value"))));
    }

    [Fact]
    public async Task Error_from_the_start_endpoint_is_shown()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        Navigation.NavigateTo($"view-as?error={ViewIssues.Deactivated}");

        var page = RenderPage<ViewAsPage>();

        page.WaitForAssertion(() => Assert.Contains("deactivated", page.Find("[data-testid='view-as-error']").TextContent));
    }

    [Fact]
    public async Task Banner_names_the_view_and_reloads_when_it_is_no_longer_allowed()
    {
        var admin = await SignInAsync("admin", [.. Permissions.All]);
        await App.CreateUserAsync("jdoe", Permissions.BookResources);
        var roleId = await DbAsync(db => Task.FromResult(db.Roles.Single(r => r.Name == "jdoe-role").Id));
        var start = await WithAsync<ViewService, ViewStart>(s => s.StartAsRolesAsync(User, [roleId], false));
        Assert.Null(start.Issue);
        var state = new FixedState(start.Principal!);
        Context.Services.AddSingleton<AuthenticationStateProvider>(state);
        // Scopes of bUnit's provider do not fall back to the application's services.
        UseOnRendererSide<ViewService>();
        Context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        var banner = Context.Render<ViewBanner>();

        Assert.Equal("Viewing as jdoe-role", banner.Find("[data-testid='view-banner-name']").TextContent);
        Navigation.NavigateTo("bookings");
        banner.WaitForAssertion(() => Assert.Equal("bookings", banner.Find("input[name='returnUrl']").GetAttribute("value")));

        // The renderer-side view service uses the test's long-lived scope, so change the stamp through it.
        var users = Context.Services.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Slotter.Data.ApplicationUser>>();
        await users.UpdateSecurityStampAsync((await users.FindByIdAsync(admin.Id))!);
        var history = Context.Services.GetRequiredService<BunitNavigationManager>().History;
        Navigation.NavigateTo("book");
        banner.WaitForAssertion(() => Assert.Contains(history, h => h.Uri.EndsWith("book") && h.Options.ForceLoad));

        var count = history.Count;
        state.Change();
        Assert.Equal(count, history.Count);
    }
}
