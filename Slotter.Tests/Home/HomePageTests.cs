using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Home;

/// <summary>Action buttons of the home page.</summary>
public sealed class HomePageTests : IAsyncLifetime
{
    private const string Password = "Secret-123";
    private readonly SlotterWebFactory _factory = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task<HttpClient> SignedInAsync(string userName, params string[] permissions)
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var user = new ApplicationUser { UserName = userName, Email = $"{userName}@example.org", EmailConfirmed = true };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            var role = new IdentityRole(userName + "-role");
            Assert.True((await roles.CreateAsync(role)).Succeeded);
            foreach (var permission in permissions)
            {
                Assert.True((await roles.AddClaimAsync(role, new Claim(Permissions.ClaimType, permission))).Succeeded);
            }

            Assert.True((await users.AddToRoleAsync(user, role.Name!)).Succeeded);
        }

        var client = _factory.Client();
        var login = await client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = userName, ["Input.Password"] = Password });
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    [Fact]
    public async Task Actions_follow_sign_in_and_permissions()
    {
        using var visitor = _factory.Client();
        using var booker = await SignedInAsync("anna", Permissions.BookResources);
        using var member = await SignedInAsync("jdoe");

        var visitorPage = await visitor.GetStringAsync("/");
        Assert.Contains("href=\"account/login?ReturnUrl=%2Fbook\"", visitorPage);
        Assert.Contains("href=\"account/login?ReturnUrl=%2Fevents\"", visitorPage);
        Assert.Contains("data-testid=\"home-book\"", await booker.GetStringAsync("/"));
        var memberPage = await member.GetStringAsync("/");
        Assert.DoesNotContain("data-testid=\"home-book\"", memberPage);
        Assert.Contains("data-testid=\"home-agenda\"", memberPage);
    }

    [Fact]
    public async Task Texts_are_german_for_a_german_browser()
    {
        using var visitor = _factory.Client();
        visitor.DefaultRequestHeaders.AcceptLanguage.ParseAdd("de-DE");

        var page = WebUtility.HtmlDecode(await visitor.GetStringAsync("/"));

        Assert.Contains("Für eine Veranstaltung anmelden", page);
        Assert.Contains("Kommende Veranstaltungen", page);
    }
}
