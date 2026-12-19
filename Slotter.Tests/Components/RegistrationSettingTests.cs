using System.Net;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>With <c>Accounts:AllowRegistration</c> false, registration pages lead to sign-in and the links disappear (local-accounts).</summary>
public sealed class RegistrationSettingTests : IAsyncLifetime
{
    private const string Password = SlotterWebFactory.UserPassword;
    private readonly SlotterWebFactory _factory = new(new Dictionary<string, string> { ["Accounts:AllowRegistration"] = "false" });
    private HttpClient _client = default!;

    public Task InitializeAsync()
    {
        _client = _factory.Client();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Theory]
    [InlineData("/account/register")]
    [InlineData("/account/register/")]
    [InlineData("/Account/Register")]
    [InlineData("/account/resend-email-confirmation")]
    [InlineData("/account/resend-email-confirmation/")]
    public async Task Registration_pages_redirect_to_sign_in(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/login", new Uri(new Uri("https://localhost"), response.Headers.Location!).AbsolutePath);
    }

    [Theory]
    [InlineData("/account/register")]
    [InlineData("/account/register/")]
    public async Task Posted_registration_creates_no_account(string path)
    {
        // The antiforgery token comes from the sign-in page, as the registration page is not shown.
        var response = await _client.PostFormAsync(path, "register", new()
        {
            ["Input.Email"] = "anna@example.org",
            ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password,
        }, "/account/login");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/login", new Uri(new Uri("https://localhost"), response.Headers.Location!).AbsolutePath);
        using var scope = _factory.Services.CreateScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync("anna@example.org"));
    }

    [Fact]
    public async Task Posted_resend_request_redirects_to_sign_in()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "anna@example.org", Email = "anna@example.org" }, Password)).Succeeded);
        }

        var response = await _client.PostFormAsync("/account/resend-email-confirmation", "resend-email-confirmation",
            new() { ["Input.Email"] = "anna@example.org" }, "/account/login");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/login", new Uri(new Uri("https://localhost"), response.Headers.Location!).AbsolutePath);
    }

    [Fact]
    public async Task Sign_in_page_links_only_to_password_reset()
    {
        var document = new HtmlParser().ParseDocument(await _client.GetStringAsync("/account/login"));

        var links = document.QuerySelectorAll("a").Select(a => a.GetAttribute("href") ?? "").ToList();
        Assert.Contains("account/forgot-password", links);
        Assert.DoesNotContain(links, l => l.Contains("account/register") || l.Contains("account/resend-email-confirmation"));
    }

    [Fact]
    public async Task Static_user_menu_offers_only_sign_in()
    {
        var document = new HtmlParser().ParseDocument(await _client.GetStringAsync("/account/login"));

        var menu = document.QuerySelector("#user-menu") ?? throw new Xunit.Sdk.XunitException("No user menu");
        Assert.Equal(["account/login"], menu.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public async Task Existing_local_account_signs_in()
    {
        await _factory.CreateUserAsync("ben");

        var response = await _client.PostFormAsync("/account/login", "login",
            new() { ["Input.UserName"] = "ben", ["Input.Password"] = Password });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(".AspNetCore.Identity.Application"));
    }
}
