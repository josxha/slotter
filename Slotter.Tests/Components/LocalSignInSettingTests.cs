using System.Net;
using System.Security.Claims;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Slotter.Authentication;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Authentication;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>With <c>Accounts:AllowLocalSignIn</c> false and OIDC as the only method (local-accounts, oidc-sign-in).</summary>
public sealed class OidcOnlySignInTests : IAsyncLifetime
{
    private readonly OidcSignInFactory _factory = new(settings: OidcSignInFactory.OidcOnly);
    private HttpClient _client = default!;

    public Task InitializeAsync()
    {
        _client = _factory.Client();
        _factory.Provider.Claims = [new("sub", "s-anna"), new("preferred_username", "anna"), new("email", "anna@example.org")];
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Theory]
    [InlineData("/account/login?ReturnUrl=%2Fbookings")]
    [InlineData("/account/login/?returnUrl=%2Fbookings")]
    public async Task Sign_in_page_goes_to_the_provider_and_back(string path)
    {
        var challenge = await _client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.Equal("/account/external-login", Location(challenge).AbsolutePath);
        Assert.Contains("ReturnUrl=%2Fbookings", Location(challenge).Query);

        var page = await OidcSignInFactory.FollowAsync(_client, challenge);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("/bookings", page.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.NotNull(await _factory.WithUsersAsync(u => u.FindByNameAsync("anna")));
    }

    [Fact]
    public async Task Page_that_needs_an_account_goes_to_the_provider()
    {
        var page = await OidcSignInFactory.FollowAsync(_client, await _client.GetAsync("/bookings"));

        Assert.Equal("/bookings", page.RequestMessage!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Rejected_sign_in_shows_the_error_and_the_provider_button_without_form()
    {
        _factory.Provider.Error = "access_denied";

        var page = await OidcSignInFactory.FollowAsync(_client, await _client.GetAsync("/account/login"));

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("/account/login", page.RequestMessage!.RequestUri!.AbsolutePath);
        var document = new HtmlParser().ParseDocument(await page.Content.ReadAsStringAsync());
        Assert.NotNull(document.QuerySelector("button[name=provider]"));
        Assert.Null(document.QuerySelector("input[type=password]"));
        Assert.Contains(document.QuerySelectorAll(".mud-alert"), a => a.TextContent.Length > 0);
    }

    [Fact]
    public async Task Posted_local_password_is_rejected()
    {
        await _factory.CreateUserAsync("ben");

        // The page has no password form, so the post is refused before any sign-in.
        var response = await _client.PostFormAsync("/account/login", "login",
            new() { ["Input.UserName"] = "ben", ["Input.Password"] = SlotterWebFactory.UserPassword }, "/account/login?error=x");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies)
                     && cookies.Any(c => c.StartsWith(".AspNetCore.Identity.Application")));
    }

    [Fact]
    public async Task Sign_in_manager_refuses_local_passwords()
    {
        await _factory.CreateUserAsync("ben");
        using var scope = _factory.Services.CreateScope();
        var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        signIn.Context = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var user = (await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByNameAsync("ben"))!;

        var result = await signIn.PasswordSignInAsync(user, SlotterWebFactory.UserPassword, false, false);

        Assert.False(result.Succeeded);
        var failed = (await _factory.EventsAsync()).Last(e => e.Type == EventTypes.Authentication.SignInFailed);
        Assert.Contains(SignInFailureReasons.LocalSignInDisabled, failed.Details.Values);
    }

    [Theory]
    [InlineData("/account/forgot-password")]
    [InlineData("/account/forgot-password/")]
    [InlineData("/account/reset-password?code=abc")]
    [InlineData("/account/register")]
    public async Task Password_and_registration_pages_redirect_to_sign_in(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/login", Location(response).AbsolutePath);
    }

    [Fact]
    public async Task Posted_password_reset_sends_no_email()
    {
        await _factory.CreateUserAsync("ben");

        var response = await _client.PostFormAsync("/account/forgot-password", "forgot-password",
            new() { ["Input.Email"] = "ben@example.org" }, "/account/login?error=x");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(_factory.Emails);
    }

    [Fact]
    public async Task Log_out_shows_the_signed_out_page()
    {
        await OidcSignInFactory.FollowAsync(_client, await _client.GetAsync("/account/login"));

        var response = await _client.PostFormAsync("/account/logout", null, new() { ["ReturnUrl"] = "bookings" }, "/account/manage");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/signed-out", Location(response).AbsolutePath);
        var page = await _client.GetAsync("/account/signed-out");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("href=\"account/login\"", await page.Content.ReadAsStringAsync());
    }

    private static Uri Location(HttpResponseMessage response) => new(new Uri("https://localhost"), response.Headers.Location!);
}

/// <summary>With <c>Accounts:AllowLocalSignIn</c> false and LDAP enabled: the form stays for the directory (local-accounts).</summary>
public sealed class LdapWithoutLocalSignInTests : IAsyncLifetime
{
    private readonly LdapFactory _factory = new();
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

    [Fact]
    public async Task Sign_in_page_shows_the_form_without_reset_or_registration_links()
    {
        var document = new HtmlParser().ParseDocument(await _client.GetStringAsync("/account/login"));

        Assert.NotNull(document.QuerySelector("input[type=password]"));
        var links = document.QuerySelectorAll("a").Select(a => a.GetAttribute("href") ?? "").ToList();
        Assert.DoesNotContain(links, l => l.Contains("forgot-password") || l.Contains("register") || l.Contains("resend-email-confirmation"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Local_account_is_rejected_despite_fallback(bool directoryDown)
    {
        await _factory.CreateUserAsync("admin");
        _factory.Directory.Down = directoryDown;

        var response = await _client.PostFormAsync("/account/login", "login",
            new() { ["Input.UserName"] = "admin", ["Input.Password"] = SlotterWebFactory.UserPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Invalid", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        using var scope = _factory.Services.CreateScope();
        var failed = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().EventLogEntries
            .Where(e => e.Type == EventTypes.Authentication.SignInFailed).AsEnumerable().Last();
        Assert.Contains(directoryDown ? SignInFailureReasons.LdapUnavailable : SignInFailureReasons.LdapRejected, failed.Details.Values);
    }

    [Fact]
    public async Task Directory_account_signs_in()
    {
        _factory.Directory.Add("jdoe", "Ldap-123", new Dictionary<string, string?> { ["mail"] = "jdoe@example.org", ["givenName"] = "Jane", ["sn"] = "Doe" });

        var response = await _client.PostFormAsync("/account/login", "login",
            new() { ["Input.UserName"] = "jdoe", ["Input.Password"] = "Ldap-123" });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Fact]
    public async Task Sessions_of_password_accounts_end_but_directory_sessions_stay()
    {
        await _factory.CreateUserAsync("ben");
        _factory.Directory.Add("jdoe", "Ldap-123", new Dictionary<string, string?> { ["mail"] = "jdoe@example.org" });
        await _client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "jdoe", ["Input.Password"] = "Ldap-123" });
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        signIn.Context = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var ben = (await users.FindByNameAsync("ben"))!;
        var jdoe = (await users.FindByNameAsync("jdoe"))!;

        Assert.Null(await signIn.ValidateSecurityStampAsync(await signIn.CreateUserPrincipalAsync(ben)));
        Assert.NotNull(await signIn.ValidateSecurityStampAsync(await signIn.CreateUserPrincipalAsync(jdoe)));

        var provider = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider>();
        var validate = provider.GetType().GetMethod("ValidateAuthenticationStateAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        async Task<bool> Valid(ApplicationUser user) => await (Task<bool>)validate.Invoke(provider,
            [new Microsoft.AspNetCore.Components.Authorization.AuthenticationState(await signIn.CreateUserPrincipalAsync(user)), CancellationToken.None])!;
        Assert.False(await Valid(ben));
        Assert.True(await Valid(jdoe));
    }

    private sealed class LdapFactory() : SlotterWebFactory(new Dictionary<string, string>
    {
        ["Accounts:AllowLocalSignIn"] = "false",
        ["Ldap:Enabled"] = "true",
        ["Ldap:Host"] = "ldap.example.org",
        ["Ldap:BaseDn"] = "dc=example,dc=org",
    })
    {
        public FakeLdapDirectory Directory { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ILdapDirectory>();
                services.AddSingleton<ILdapDirectory>(Directory);
            });
        }
    }
}
