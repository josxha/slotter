using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Components.Layout;

namespace Slotter.Tests.Components;

/// <summary>The navigation re-evaluates permissions on every navigation, for daily and management entries alike.</summary>
public sealed class NavMenuRefreshTests : PageTestContext
{
    private static string[] Hrefs(IRenderedComponent<NavMenu> menu) => menu.FindAll("a").Select(a => a.GetAttribute("href") ?? "").ToArray();

    [Fact]
    public async Task Granted_permission_shows_on_the_next_navigation()
    {
        await App.CreateUserAsync("admin");
        await SignInAsync("anna");
        var menu = RenderPage<NavMenu>();
        // Wait for the first check to finish; otherwise it may cache the old permissions after the clock moves.
        menu.WaitForAssertion(() => Assert.Contains("calendar", Hrefs(menu)));
        Assert.DoesNotContain("blocked-times", Hrefs(menu));
        Assert.Empty(menu.FindAll("[data-testid='nav-category']"));

        using (var scope = App.Services.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var role = (await roles.FindByNameAsync("anna-role"))!;
            await roles.AddClaimAsync(role, new Claim(Permissions.ClaimType, Permissions.ManageBlockedTimes));
            await roles.AddClaimAsync(role, new Claim(Permissions.ClaimType, Permissions.ManageRoles));
        }

        Clock.Advance(PermissionCache.Lifetime + TimeSpan.FromSeconds(1));
        await menu.InvokeAsync(() => Navigation.NavigateTo("calendar"));

        menu.WaitForAssertion(() =>
        {
            Assert.Contains("blocked-times", Hrefs(menu));
            Assert.Contains("roles", Hrefs(menu));
        });
        var heading = menu.Find("[data-testid='nav-category-heading']");
        Assert.Equal("heading", heading.GetAttribute("role"));
        Assert.Equal("2", heading.GetAttribute("aria-level"));
    }
}
