using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
using Slotter.Configuration;
using Slotter.Components.Pages.Users;
using Slotter.Users;

namespace Slotter.Tests.Components;

/// <summary>The user list: search, status filter and paging (user-management-ui).</summary>
public sealed class UserListPageTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        for (var i = 0; i < UserAdminService.PageSize; i++)
        {
            await App.CreateUserAsync($"user{i:00}");
        }
    }

    private static string Grid(IRenderedComponent<UserList> page) => page.Find("[data-testid='users']").TextContent;

    [Fact]
    public async Task Changed_filter_starts_on_the_first_page()
    {
        var page = RenderPage<UserList>();
        page.WaitForAssertion(() => Assert.Contains("admin", Grid(page)));
        await page.InvokeAsync(() => page.FindAll("button")
            .Single(b => b.GetAttribute("aria-label")?.Contains("Next", StringComparison.OrdinalIgnoreCase) == true)
            .ClickAsync(new MouseEventArgs()));
        page.WaitForAssertion(() => Assert.Contains("user49", Grid(page)));

        await SelectAsync(page, "Status", "Active");

        page.WaitForAssertion(() => Assert.Contains("admin", Grid(page)));
        Assert.DoesNotContain("user49", Grid(page));
    }

    [Fact]
    public async Task Search_on_the_first_page_reloads_the_list()
    {
        var page = RenderPage<UserList>();
        page.WaitForAssertion(() => Assert.Contains("user00", Grid(page)));

        await TypeAsync(page, "Search (user name, name, email, attributes)", "user07");

        page.WaitForAssertion(() => Assert.DoesNotContain("user00", Grid(page)));
        Assert.Contains("user07", Grid(page));
    }

    [Fact]
    public void Without_local_sign_in_offers_no_new_user()
    {
        Context.Services.AddSingleton(new Slotter.Authentication.SignInModes(Options.Create(new AccountOptions { AllowLocalSignIn = false }),
            Options.Create(new Slotter.Authentication.OidcOptions()), App.Services.GetRequiredService<Slotter.Authentication.LdapAuthenticator>()));
        UseOnRendererSide<UserAdminService>();

        var page = RenderPage<UserList>();

        page.WaitForAssertion(() => Assert.Contains("admin", Grid(page)));
        Assert.DoesNotContain(page.FindAll("a"), a => a.GetAttribute("href") == "users/new");
    }
}
