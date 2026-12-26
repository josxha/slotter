using System.Net;
using System.Security.Claims;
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

namespace Slotter.Tests.Legal;

/// <summary>Legal settings shared by the first sign-in tests: terms as file, privacy policy as URL.</summary>
internal static class LegalSettings
{
    private static readonly string Terms = WriteTerms();

    public static Dictionary<string, string> With(IReadOnlyDictionary<string, string> settings) =>
        new(settings) { ["Legal:TermsOfUse:File"] = Terms, ["Legal:PrivacyPolicy:Url"] = "https://example.org/privacy" };

    public static readonly Dictionary<string, string> BothChecked = new() { ["Input.AcceptTerms"] = "true", ["Input.ConfirmPrivacyPolicy"] = "true" };

    private static string WriteTerms()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory("slotter-legal-signin-").FullName, "terms.md");
        File.WriteAllText(path, "# Terms");
        return path;
    }

    public static Uri Location(HttpResponseMessage response) => new(new Uri("https://localhost"), response.Headers.Location!);
}

/// <summary>First OIDC sign-in with legal documents (oidc-sign-in, "Legal documents on first sign-in").</summary>
public sealed class LegalFirstOidcSignInTests : IAsyncLifetime
{
    private readonly OidcSignInFactory _factory = new(settings: LegalSettings.With(new Dictionary<string, string>
    {
        ["Oidc:Enabled"] = "true",
        ["Oidc:Authority"] = "https://idp.example.org",
        ["Oidc:ClientId"] = "slotter",
    }));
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

    private Task<ApplicationUser?> AnnaAsync() => _factory.WithUsersAsync(u => u.FindByLoginAsync(OidcOptions.Scheme, "s-anna"));

    [Fact]
    public async Task Conflicting_account_is_rejected_before_the_confirmation_page()
    {
        await _factory.CreateUserAsync("anna");

        var page = await OidcSignInFactory.SignInWithProviderAsync(_client, "/bookings");

        Assert.Equal("/account/login", page.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("error=AccountConflict", page.RequestMessage.RequestUri.Query);
        Assert.Null(await AnnaAsync());
    }

    [Fact]
    public async Task Account_created_meanwhile_rejects_the_confirmation()
    {
        await OidcSignInFactory.SignInWithProviderAsync(_client, "/bookings");
        await _factory.CreateUserAsync("anna");

        var response = await _client.PostFormAsync("/account/confirm-legal-documents?ReturnUrl=%2Fbookings", "confirm-legal-documents", LegalSettings.BothChecked);

        var location = LegalSettings.Location(response);
        Assert.Equal("/account/login", location.AbsolutePath);
        Assert.Contains("error=AccountConflict", location.Query);
        Assert.Contains("ReturnUrl=%2Fbookings", location.Query);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("Identity.External=;"));
        Assert.Null(await AnnaAsync());
    }

    /// <summary>Declining must end the external sign-in, or the OIDC-only sign-in page would lead straight back to the confirmation.</summary>
    [Fact]
    public async Task Cancel_ends_the_external_sign_in()
    {
        await OidcSignInFactory.SignInWithProviderAsync(_client, "/bookings");

        var response = await _client.PostFormAsync("/account/confirm-legal-documents", "cancel-legal-documents", []);

        Assert.Equal("/", LegalSettings.Location(response).AbsolutePath);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("Identity.External=;"));
        Assert.Null(await AnnaAsync());
    }

    [Fact]
    public async Task New_user_sees_the_confirmation_page_and_no_account_exists()
    {
        var page = await OidcSignInFactory.SignInWithProviderAsync(_client, "/bookings");

        Assert.Equal("/account/confirm-legal-documents", page.RequestMessage!.RequestUri!.AbsolutePath);
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains("data-mud-static-name=\"Input.AcceptTerms\"", html);
        Assert.Contains("data-mud-static-name=\"Input.ConfirmPrivacyPolicy\"", html);
        Assert.Matches("<button[^>]*form=\"cancel-legal-documents\"", html);
        Assert.Null(await AnnaAsync());
    }

    [Fact]
    public async Task Submitting_without_the_checkboxes_creates_no_account()
    {
        await OidcSignInFactory.SignInWithProviderAsync(_client, "/bookings");

        var response = await _client.PostFormAsync("/account/confirm-legal-documents?ReturnUrl=%2Fbookings", "confirm-legal-documents", []);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Accept the terms of use to continue.", await response.Content.ReadAsStringAsync());
        Assert.Null(await AnnaAsync());
    }

    [Fact]
    public async Task Confirming_creates_the_account_with_the_times_and_signs_in()
    {
        await OidcSignInFactory.SignInWithProviderAsync(_client, "/bookings");

        var response = await _client.PostFormAsync("/account/confirm-legal-documents?ReturnUrl=%2Fbookings", "confirm-legal-documents", LegalSettings.BothChecked);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/bookings", LegalSettings.Location(response).AbsolutePath);
        var anna = await AnnaAsync();
        Assert.Equal(LoginMethod.Oidc, anna!.LoginMethod);
        Assert.NotNull(anna.TermsAcceptedAt);
        Assert.NotNull(anna.PrivacyPolicyConfirmedAt);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/account/manage")).StatusCode);
    }

    [Fact]
    public async Task Linked_account_is_not_asked()
    {
        await OidcSignInFactory.SignInWithProviderAsync(_client);
        await _client.PostFormAsync("/account/confirm-legal-documents", "confirm-legal-documents", LegalSettings.BothChecked);
        using var second = _factory.Client();

        var page = await OidcSignInFactory.SignInWithProviderAsync(second, "/bookings");

        Assert.Equal("/bookings", page.RequestMessage!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Conflict_is_rejected_before_the_confirmation()
    {
        await _factory.CreateUserAsync("anna");

        var page = await OidcSignInFactory.SignInWithProviderAsync(_client);

        Assert.Equal("/account/login", page.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains(await _factory.EventsAsync(), e => e.Details.GetValueOrDefault(EventDetailKeys.Reason) == SignInFailureReasons.AccountConflict);
    }

    [Fact]
    public async Task Confirmation_page_without_a_pending_sign_in_goes_to_sign_in()
    {
        var response = await _client.GetAsync("/account/confirm-legal-documents");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/login", LegalSettings.Location(response).AbsolutePath);
        Assert.Contains("error=LoadFailed", LegalSettings.Location(response).Query);
    }
}

/// <summary>First LDAP sign-in with legal documents (ldap-sign-in, "Legal documents on first sign-in").</summary>
public sealed class LegalFirstLdapSignInTests : IAsyncLifetime
{
    private readonly LdapFactory _factory = new();
    private HttpClient _client = default!;

    public Task InitializeAsync()
    {
        _client = _factory.Client();
        _factory.Directory.Add("jdoe", "Ldap-123", new Dictionary<string, string?> { ["mail"] = "jdoe@example.org", ["givenName"] = "Jane", ["sn"] = "Doe" });
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private Task<HttpResponseMessage> SignInAsync(HttpClient client, bool rememberMe = false)
    {
        var fields = new Dictionary<string, string> { ["Input.UserName"] = "jdoe", ["Input.Password"] = "Ldap-123" };
        if (rememberMe)
        {
            fields["Input.RememberMe"] = "true";
        }

        return client.PostFormAsync("/account/login?ReturnUrl=%2Fbookings", "login", fields);
    }

    private async Task<ApplicationUser?> JdoeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByNameAsync("jdoe");
    }

    [Fact]
    public async Task New_directory_user_goes_to_the_confirmation_page_without_account()
    {
        var response = await SignInAsync(_client);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/confirm-legal-documents", LegalSettings.Location(response).AbsolutePath);
        Assert.Null(await JdoeAsync());
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(PendingLdapSignIn.CookieName));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Ldap-123", cookie);
    }

    [Fact]
    public async Task Submitting_without_the_checkboxes_creates_no_account()
    {
        await SignInAsync(_client);

        var response = await _client.PostFormAsync("/account/confirm-legal-documents?ReturnUrl=%2Fbookings", "confirm-legal-documents",
            new() { ["Input.AcceptTerms"] = "true" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Confirm that you have read the privacy policy to continue.", await response.Content.ReadAsStringAsync());
        Assert.Null(await JdoeAsync());
    }

    [Fact]
    public async Task Confirming_creates_the_directory_account_with_the_times_and_signs_in()
    {
        await SignInAsync(_client, rememberMe: true);

        var response = await _client.PostFormAsync("/account/confirm-legal-documents?ReturnUrl=%2Fbookings", "confirm-legal-documents", LegalSettings.BothChecked);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/bookings", LegalSettings.Location(response).AbsolutePath);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(".AspNetCore.Identity.Application") && c.Contains("expires", StringComparison.OrdinalIgnoreCase));
        var jdoe = await JdoeAsync();
        Assert.Equal((LoginMethod.Ldap, "Jane", "jdoe@example.org"), (jdoe!.LoginMethod, jdoe.FirstName, jdoe.Email));
        Assert.NotNull(jdoe.TermsAcceptedAt);
        Assert.NotNull(jdoe.PrivacyPolicyConfirmedAt);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/account/manage")).StatusCode);
    }

    [Fact]
    public async Task Existing_directory_account_is_not_asked()
    {
        await SignInAsync(_client);
        await _client.PostFormAsync("/account/confirm-legal-documents", "confirm-legal-documents", LegalSettings.BothChecked);
        using var second = _factory.Client();

        var response = await SignInAsync(second);

        Assert.Equal("/bookings", LegalSettings.Location(response).AbsolutePath);
    }

    /// <summary>The pending cookie is not single-use: replayed after the account exists, it must not sign in without the sign-in checks.</summary>
    [Fact]
    public async Task Replayed_pending_sign_in_does_not_sign_in_an_existing_account()
    {
        var signIn = await SignInAsync(_client);
        var pending = Assert.Single(signIn.Headers.GetValues("Set-Cookie"), c => c.StartsWith(PendingLdapSignIn.CookieName)).Split(';')[0];
        await _client.PostFormAsync("/account/confirm-legal-documents", "confirm-legal-documents", LegalSettings.BothChecked);
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var jdoe = (await users.FindByNameAsync("jdoe"))!;
            jdoe.IsDeactivated = true;
            await users.UpdateAsync(jdoe);
        }

        using var other = _factory.Client();
        other.DefaultRequestHeaders.Add("Cookie", pending);
        var response = await other.PostFormAsync("/account/confirm-legal-documents", "confirm-legal-documents", LegalSettings.BothChecked);

        Assert.Equal("/account/login", LegalSettings.Location(response).AbsolutePath);
        Assert.DoesNotContain(response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [], c => c.StartsWith(".AspNetCore.Identity.Application="));
    }

    [Fact]
    public async Task Cancel_ends_the_pending_sign_in()
    {
        await SignInAsync(_client);

        var response = await _client.PostFormAsync("/account/confirm-legal-documents", "cancel-legal-documents", []);

        Assert.Equal("/", LegalSettings.Location(response).AbsolutePath);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(PendingLdapSignIn.CookieName + "=;"));
        Assert.Equal("/account/login", LegalSettings.Location(await _client.GetAsync("/account/confirm-legal-documents")).AbsolutePath);
        Assert.Null(await JdoeAsync());
    }

    [Fact]
    public async Task Directory_entry_too_large_for_the_cookie_is_rejected()
    {
        _factory.Directory.Add("big", "Ldap-123", new Dictionary<string, string?> { ["mail"] = "big@example.org", ["givenName"] = new string('x', 4000) });

        var response = await _client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "big", ["Input.Password"] = "Ldap-123" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Sign-in at the provider could not be completed.", System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Tampered_pending_sign_in_is_rejected()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/account/confirm-legal-documents");
        request.Headers.Add("Cookie", $"{PendingLdapSignIn.CookieName}=forged");

        var response = await _client.SendAsync(request);

        Assert.Equal("/account/login", LegalSettings.Location(response).AbsolutePath);
    }

    [Fact]
    public async Task Expired_pending_sign_in_is_rejected()
    {
        await SignInAsync(_client);
        _factory.Clock.Advance(PendingLdapSignIn.Lifetime + TimeSpan.FromSeconds(1));

        var response = await _client.GetAsync("/account/confirm-legal-documents");

        Assert.Equal("/account/login", LegalSettings.Location(response).AbsolutePath);
        Assert.Null(await JdoeAsync());
    }

    private sealed class LdapFactory() : SlotterWebFactory(LegalSettings.With(new Dictionary<string, string>
    {
        ["Accounts:AllowLocalSignIn"] = "false",
        ["Ldap:Enabled"] = "true",
        ["Ldap:Host"] = "ldap.example.org",
        ["Ldap:BaseDn"] = "dc=example,dc=org",
    }))
    {
        public FakeLdapDirectory Directory { get; } = new();

        public ShiftedClock Clock { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ILdapDirectory>();
                services.AddSingleton<ILdapDirectory>(Directory);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Clock);
            });
        }
    }
}

/// <summary>The system time plus an offset that tests can advance.</summary>
public sealed class ShiftedClock : TimeProvider
{
    private TimeSpan _offset;

    public void Advance(TimeSpan by) => _offset += by;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _offset;
}
