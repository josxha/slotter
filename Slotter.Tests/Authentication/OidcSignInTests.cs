using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Slotter.Authentication;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;

namespace Slotter.Tests.Authentication;

public sealed class OidcSignInTests : IDisposable
{
    private readonly OidcSignInFactory _app = new();

    public void Dispose() => _app.Dispose();

    private void ProviderReturns(string subject, string userName, string email, string lastName = "Muster") =>
        _app.Provider.Claims =
        [
            new Claim("sub", subject), new Claim("preferred_username", userName), new Claim("email", email),
            new Claim("given_name", "Anna"), new Claim("family_name", lastName),
        ];

    private Task<ApplicationUser?> BySubjectAsync(string subject) => _app.WithUsersAsync(u => u.FindByLoginAsync(OidcOptions.Scheme, subject));

    private async Task<ApplicationUser> LocalUserAsync(string userName, string email, string password = "Secret-123")
    {
        var user = new ApplicationUser { UserName = userName, Email = email, EmailConfirmed = true };
        Assert.True((await _app.WithUsersAsync(u => u.CreateAsync(user, password))).Succeeded);
        return user;
    }

    private async Task<HttpClient> SignedInOidcClientAsync()
    {
        ProviderReturns("s-anna", "anna", "anna@example.org");
        var client = _app.Client();
        await OidcSignInFactory.SignInWithProviderAsync(client);
        return client;
    }

    [Fact]
    public async Task Login_page_shows_the_provider_button()
    {
        var html = await _app.Client().GetStringAsync("/account/login");

        Assert.Contains("value=\"oidc\"", html);
        Assert.Contains("Test provider", html);
    }

    [Fact]
    public async Task First_sign_in_creates_account_and_signs_in()
    {
        ProviderReturns("s-anna", "anna", "anna@example.org");
        var client = _app.Client();

        var response = await OidcSignInFactory.SignInWithProviderAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var user = await BySubjectAsync("s-anna");
        Assert.Equal(("anna", LoginMethod.Oidc), (user!.UserName, user.LoginMethod));
        Assert.True(await _app.WithUsersAsync(u => u.IsInRoleAsync(user, Roles.Administrator)));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/account/manage")).StatusCode);
        var signIn = Assert.Single(await _app.EventsAsync(), e => e.Type == EventTypes.Authentication.SignInSucceeded);
        Assert.Equal(("anna", SignInMethods.Oidc), (signIn.ActorName, signIn.Details[EventDetailKeys.Method]));
    }

    [Theory]
    [InlineData("/roles", "/")]
    [InlineData("/calendar", "/calendar")]
    public async Task Return_url_to_a_page_the_user_may_not_open_leads_home(string returnUrl, string expectedPath)
    {
        // The first account becomes administrator; "ben" holds no permission.
        await SignedInOidcClientAsync();
        ProviderReturns("s-ben", "ben", "ben@example.org");

        var response = await OidcSignInFactory.SignInWithProviderAsync(_app.Client(), returnUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expectedPath, response.RequestMessage!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Second_sign_in_updates_the_name()
    {
        ProviderReturns("s-anna", "anna", "anna@example.org");
        await OidcSignInFactory.SignInWithProviderAsync(_app.Client());

        ProviderReturns("s-anna", "anna", "anna@example.org", lastName: "Beispiel");
        await OidcSignInFactory.SignInWithProviderAsync(_app.Client());

        Assert.Equal("Beispiel", (await BySubjectAsync("s-anna"))!.LastName);
    }

    [Fact]
    public async Task Conflict_with_local_account_shows_message_and_records_event()
    {
        await LocalUserAsync("anna", "anna@example.org");
        ProviderReturns("s-anna", "anna", "anna@example.org");

        var response = await OidcSignInFactory.SignInWithProviderAsync(_app.Client());

        Assert.Contains("already used by another account", await response.Content.ReadAsStringAsync());
        Assert.Null(await BySubjectAsync("s-anna"));
        var failed = Assert.Single(await _app.EventsAsync(), e => e.Type == EventTypes.Authentication.SignInFailed);
        Assert.Equal((SignInMethods.Oidc, SignInFailureReasons.AccountConflict),
            (failed.Details[EventDetailKeys.Method], failed.Details[EventDetailKeys.Reason]));
    }

    [Fact]
    public async Task Locked_account_goes_to_lockout_page_without_profile_update()
    {
        ProviderReturns("s-anna", "anna", "anna@example.org");
        await OidcSignInFactory.SignInWithProviderAsync(_app.Client());
        await _app.WithUsersAsync(async u =>
        {
            var user = (await u.FindByLoginAsync(OidcOptions.Scheme, "s-anna"))!;
            await u.SetLockoutEnabledAsync(user, true);
            return await u.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddDays(1));
        });

        ProviderReturns("s-anna", "anna", "anna@example.org", lastName: "Neu");
        var client = _app.Client();
        var response = await OidcSignInFactory.SignInWithProviderAsync(client);

        Assert.EndsWith("/account/lockout", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Equal("Muster", (await BySubjectAsync("s-anna"))!.LastName);
        var locked = Assert.Single(await _app.EventsAsync(), e => e.Type == EventTypes.Authentication.LockedOut);
        Assert.Equal(SignInMethods.Oidc, locked.Details[EventDetailKeys.Method]);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/account/manage")).StatusCode);
    }

    [Fact]
    public async Task Provider_error_shows_message_and_records_event()
    {
        _app.Provider.Error = "access_denied";

        var response = await OidcSignInFactory.SignInWithProviderAsync(_app.Client(), "/event-log");

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("reported an error", html);
        Assert.Contains("ReturnUrl=%2Fevent-log", response.RequestMessage!.RequestUri!.Query);
        Assert.DoesNotContain("access_denied", html);
        var failed = Assert.Single(await _app.EventsAsync(), e => e.Type == EventTypes.Authentication.SignInFailed);
        Assert.Equal((SignInMethods.Oidc, SignInFailureReasons.ProviderError),
            (failed.Details[EventDetailKeys.Method], failed.Details[EventDetailKeys.Reason]));
    }

    [Fact]
    public async Task Missing_user_name_and_email_is_rejected()
    {
        _app.Provider.Claims = [new Claim("sub", "s-anna"), new Claim("given_name", "Anna")];

        var response = await OidcSignInFactory.SignInWithProviderAsync(_app.Client());

        Assert.Contains("did not send a user name or email address", await response.Content.ReadAsStringAsync());
        var failed = Assert.Single(await _app.EventsAsync(), e => e.Type == EventTypes.Authentication.SignInFailed);
        Assert.Equal(SignInFailureReasons.MissingClaims, failed.Details[EventDetailKeys.Reason]);
    }

    [Fact]
    public async Task Oidc_account_cannot_change_email()
    {
        var client = await SignedInOidcClientAsync();

        var page = await client.GetStringAsync("/account/manage/email");
        var response = await OidcSignInFactory.PostFormAsync(client, "/account/manage/email", "change-email",
            new() { ["Input.NewEmail"] = "other@example.org" });

        Assert.Contains("managed by your sign-in provider", page);
        Assert.DoesNotContain("Input.NewEmail", page);
        Assert.NotEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(_app.Emails);
        Assert.Equal("anna@example.org", (await BySubjectAsync("s-anna"))!.Email);
    }

    [Fact]
    public async Task Local_account_can_request_email_change()
    {
        await LocalUserAsync("ben", "ben@example.org");
        var client = _app.Client();
        await OidcSignInFactory.SignInLocalAsync(client, "ben", "Secret-123");

        await OidcSignInFactory.PostFormAsync(client, "/account/manage/email", "change-email", new() { ["Input.NewEmail"] = "new@example.org" });

        var mail = Assert.Single(_app.Emails);
        Assert.Equal(("new@example.org", EmailTypes.ConfirmEmail), (mail.To.Address, mail.Type));
    }

    [Fact]
    public async Task Oidc_account_cannot_set_a_password()
    {
        var client = await SignedInOidcClientAsync();

        var page = await client.GetStringAsync("/account/manage/set-password");
        await OidcSignInFactory.PostFormAsync(client, "/account/manage/set-password", "set-password",
            new() { ["Input.NewPassword"] = "Secret-123", ["Input.ConfirmPassword"] = "Secret-123" });
        var menu = await client.GetStringAsync("/account/manage");

        Assert.Contains("password is managed by your sign-in provider", page);
        Assert.DoesNotContain("account/manage/change-password", menu);
        Assert.False(await _app.WithUsersAsync(async u => await u.HasPasswordAsync((await u.FindByLoginAsync(OidcOptions.Scheme, "s-anna"))!)));
    }

    [Fact]
    public async Task Local_account_can_change_password()
    {
        await LocalUserAsync("ben", "ben@example.org");
        var client = _app.Client();
        await OidcSignInFactory.SignInLocalAsync(client, "ben", "Secret-123");

        await OidcSignInFactory.PostFormAsync(client, "/account/manage/change-password", "change-password",
            new() { ["Input.OldPassword"] = "Secret-123", ["Input.NewPassword"] = "Secret-456", ["Input.ConfirmPassword"] = "Secret-456" });

        Assert.True(await _app.WithUsersAsync(async u => await u.CheckPasswordAsync((await u.FindByNameAsync("ben"))!, "Secret-456")));
    }

    [Fact]
    public async Task Forgot_password_sends_no_email_for_oidc_account()
    {
        await SignedInOidcClientAsync();
        await LocalUserAsync("ben", "ben@example.org");
        var client = _app.Client();

        var oidc = await OidcSignInFactory.PostFormAsync(client, "/account/forgot-password", "forgot-password", new() { ["Input.Email"] = "anna@example.org" });
        await _app.EmailsSentAsync();
        Assert.Empty(_app.Emails);
        var local = await OidcSignInFactory.PostFormAsync(client, "/account/forgot-password", "forgot-password", new() { ["Input.Email"] = "ben@example.org" });

        Assert.Equal(oidc.Headers.Location, local.Headers.Location);
        await _app.EmailsSentAsync();
        var mail = Assert.Single(_app.Emails);
        Assert.Equal(("ben@example.org", EmailTypes.PasswordReset), (mail.To.Address, mail.Type));
    }

    [Fact]
    public async Task Login_page_has_no_provider_panel_when_oidc_is_disabled()
    {
        using var app = new OidcSignInFactory(withProvider: false);

        var html = await app.Client().GetStringAsync("/account/login");

        Assert.DoesNotContain("perform-external-login", html);
        Assert.DoesNotContain("Use another service to log in", html);
    }

    [Fact]
    public async Task Oidc_account_has_no_two_factor_setup()
    {
        var client = await SignedInOidcClientAsync();

        var menu = await client.GetStringAsync("/account/manage");
        var page = await client.GetAsync("/account/manage/enable-authenticator");

        Assert.DoesNotContain("account/manage/two-factor-authentication", menu);
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.EndsWith("/account/manage", page.Headers.Location!.OriginalString);
        Assert.False(await _app.WithUsersAsync(async u => await u.GetTwoFactorEnabledAsync((await u.FindByLoginAsync(OidcOptions.Scheme, "s-anna"))!)));
    }

    [Fact]
    public async Task Deactivated_account_is_rejected_and_recorded_once()
    {
        ProviderReturns("s-anna", "anna", "anna@example.org");
        await OidcSignInFactory.SignInWithProviderAsync(_app.Client());
        await _app.WithUsersAsync(async u =>
        {
            var user = (await u.FindByLoginAsync(OidcOptions.Scheme, "s-anna"))!;
            user.IsDeactivated = true;
            return await u.UpdateAsync(user);
        });

        var client = _app.Client();
        var response = await OidcSignInFactory.SignInWithProviderAsync(client);

        Assert.Contains("account is deactivated", await response.Content.ReadAsStringAsync());
        var failed = Assert.Single(await _app.EventsAsync(), e => e.Type == EventTypes.Authentication.SignInFailed);
        Assert.Equal((SignInMethods.Oidc, SignInFailureReasons.Deactivated),
            (failed.Details[EventDetailKeys.Method], failed.Details[EventDetailKeys.Reason]));
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/account/manage")).StatusCode);
    }
}
