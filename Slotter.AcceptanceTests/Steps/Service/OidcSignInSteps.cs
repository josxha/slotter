using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authentication;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Web;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// OIDC sign-in over HTTP against a stand-in provider (<see cref="SlotterServer.Oidc"/>) registered as scheme <c>oidc</c>. The provider
/// returns subject "s-anna", user name "anna", email "anna@example.org" (verified), first name "Anna" and last name "Muster" unless a
/// step changes a claim.
/// </summary>
[Binding]
[Scope(Feature = "oidc-sign-in")]
public sealed class OidcSignInSteps(SlotterDriver driver, ServiceSteps service) : IDisposable
{
    private readonly Dictionary<string, string?> _claims = new()
    {
        ["sub"] = "s-anna", ["preferred_username"] = "anna", ["email"] = "anna@example.org", ["given_name"] = "Anna", ["family_name"] = "Muster",
    };

    private readonly Dictionary<string, string> _settings = [];
    private readonly AccountClient _account = new(driver);
    private FormOutcome? _outcome;
    private Exception? _startup;
    private readonly Dictionary<string, string> _pages = [];
    private UserResult? _edit;

    public void Dispose() => _account.Dispose();

    private void Start(bool withAdmin = true)
    {
        if (!driver.HasServerStarted)
        {
            driver.UseOidc = true;
            foreach (var (key, value) in _settings)
            {
                driver.Configure(key, value);
            }
        }

        _ = driver.Server;
        if (withAdmin)
        {
            // The first account becomes administrator; the OIDC users are not meant to.
            driver.AdministratorAsync().GetAwaiter().GetResult();
        }
    }

    private async Task<FormOutcome> SignInAsync(AccountClient? client = null)
    {
        Start();
        driver.Server.Oidc.Claims = [.. _claims.Where(c => c.Value is not null).Select(c => new Claim(c.Key, c.Value!))];
        _outcome = await (client ?? _account).SignInWithProviderAsync();
        return _outcome;
    }

    private async Task<ApplicationUser?> BySubjectAsync(string subject = "s-anna")
    {
        using var scope = driver.Server.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByLoginAsync(OidcOptions.Scheme, subject);
    }

    private async Task<int> AccountsAsync()
    {
        await using var db = await driver.DbAsync();
        return await db.Users.CountAsync();
    }

    private async Task<Slotter.EventLog.EventLogEntry> FailedSignInAsync(string reason)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.Authentication.SignInFailed);
        Assert.Equal((SignInMethods.Oidc, reason), (entry.Details[EventDetailKeys.Method], entry.Details[EventDetailKeys.Reason]));
        return entry;
    }

    /// <summary>A signed-in OIDC user "anna".</summary>
    private async Task SignedInAsync()
    {
        if (await SignInAsync() is { SignedIn: false, Location: ConfirmPage })
        {
            _outcome = await _account.PostAsync(ConfirmPage, "confirm-legal-documents", BothChecked);
        }

        Assert.True(_outcome!.SignedIn, "The OIDC sign-in failed.");
    }

    private const string ConfirmPage = "/account/confirm-legal-documents";

    private static Dictionary<string, string> BothChecked => new() { ["Input.AcceptTerms"] = "true", ["Input.ConfirmPrivacyPolicy"] = "true" };

    private async Task<string?> AttributeAsync(string key)
    {
        await using var db = await driver.DbAsync();
        var id = (await BySubjectAsync())!.Id;
        return await db.UserAttributeValues.Where(v => v.UserId == id && v.Key == key).Select(v => v.Value).SingleOrDefaultAsync();
    }

    // --- Configuration ---

    [When(@"^`Oidc:Enabled` is false or missing$")]
    public async Task Disabled()
    {
        foreach (var enabled in new string?[] { "false", null })
        {
            var settings = enabled is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["Oidc:Enabled"] = enabled };
            await using var app = new SlotterWebFactory(settings);
            var client = app.Client();
            _pages[$"login {enabled}"] = await client.GetStringAsync("/account/login");
            _pages[$"callback {enabled}"] = ((int)(await client.GetAsync(OidcOptions.CallbackPath)).StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    [Then(@"^the login page shows no OIDC button and the OIDC callback path is not handled$")]
    public void NoButton()
    {
        foreach (var (key, value) in _pages)
        {
            if (key.StartsWith("login", StringComparison.Ordinal))
            {
                Assert.DoesNotContain("value=\"oidc\"", value);
            }
            else
            {
                Assert.Equal("404", value);
            }
        }
    }

    [When(@"^`Oidc:Enabled` is true and authority and client id are set$")]
    public async Task Enabled()
    {
        await using var app = new SlotterWebFactory(new Dictionary<string, string>
        {
            ["Oidc:Enabled"] = "true", ["Oidc:Authority"] = "https://id.example.org", ["Oidc:ClientId"] = "slotter",
            ["Oidc:ClientSecret"] = "secret", ["Oidc:DisplayName"] = "University account",
        });
        _pages["login"] = await app.Client().GetStringAsync("/account/login");
    }

    [Then(@"^the login page shows a button labeled with `Oidc:DisplayName` next to the local login form$")]
    public void ButtonShown()
    {
        var html = WebUtility.HtmlDecode(_pages["login"]);
        Assert.Contains("value=\"oidc\"", html);
        Assert.Contains("University account", html);
        Assert.Contains("name=\"Input.Password\"", html);
    }

    [When(@"^`Oidc:Enabled` is true and `Oidc:Authority` or `Oidc:ClientId` is empty$")]
    public void Incomplete()
    {
        foreach (var (key, missing) in new[] { ("authority", "Oidc:Authority"), ("client", "Oidc:ClientId") })
        {
            var settings = new Dictionary<string, string>
            {
                ["Oidc:Enabled"] = "true", ["Oidc:Authority"] = "https://id.example.org", ["Oidc:ClientId"] = "slotter", [missing] = "",
            };
            using var app = new SlotterWebFactory(settings);
            var error = Record.Exception(() => app.Services);
            _pages[missing] = error?.ToString() ?? "";
        }
    }

    [Then(@"^the application fails at startup with a message naming the missing setting$")]
    public void FailsNaming()
    {
        Assert.Contains("Oidc:Authority", _pages["Oidc:Authority"]);
        Assert.Contains("Oidc:ClientId", _pages["Oidc:ClientId"]);
    }

    // --- Accounts ---

    /// <summary>Completes sign-in at the provider, lands on the confirmation page and submits it with both checkboxes or none.</summary>
    [When(@"^a user without a Slotter account completes sign-in at the provider(, accepts the terms of use and confirms the privacy policy| and submits the page without accepting the terms of use)$")]
    public async Task NewUserConfirms(string action)
    {
        await SignInAsync();
        Assert.Equal((false, ConfirmPage), (_outcome!.SignedIn, _outcome.Location));
        _outcome = await _account.PostAsync(ConfirmPage, "confirm-legal-documents", action.StartsWith(", accepts", StringComparison.Ordinal) ? BothChecked : []);
    }

    [Then(@"^an account with login method `Oidc` exists with the times of acceptance and confirmation, and the user is signed in$")]
    public async Task AccountWithConfirmations()
    {
        Assert.True(_outcome!.SignedIn);
        var user = (await BySubjectAsync())!;
        var now = driver.Server.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        Assert.Equal((LoginMethod.Oidc, now, now), (user.LoginMethod, user.TermsAcceptedAt, user.PrivacyPolicyConfirmedAt));
    }

    [Then(@"^no account exists, the user is not signed in and the checkbox shows an error$")]
    public async Task NoAccountCheckboxError()
    {
        Assert.False(_outcome!.SignedIn);
        Assert.True(_outcome.Shows(SlotterDriver.TextIn("en", "Legal_AcceptTerms_Required")), "The page shows no checkbox error.");
        Assert.Null(await BySubjectAsync());
    }

    [Then(@"^that account is signed in without the confirmation page$")]
    public async Task SignedInWithoutConfirmation()
    {
        Assert.True(_outcome!.SignedIn);
        Assert.NotEqual(ConfirmPage, _outcome.Location);
        Assert.NotNull(await BySubjectAsync());
        Assert.Equal(2, await AccountsAsync()); // the administrator and the returning user
    }

    [When(@"^a user without a Slotter account completes sign-in at the provider$")]
    public Task NewUser() => SignInAsync();

    [Then(@"^an account with login method `Oidc` and the mapped profile data exists, it is linked to the subject, and the user is signed in$")]
    public async Task AccountCreated()
    {
        Assert.True(_outcome!.SignedIn);
        var user = (await BySubjectAsync())!;
        Assert.Equal((LoginMethod.Oidc, "anna", "anna@example.org", "Anna", "Muster"), (user.LoginMethod, user.UserName, user.Email, user.FirstName, user.LastName));
        Assert.Equal(HttpStatusCode.OK, (await _account.GetAsync("/account/manage")).StatusCode);
    }

    [When(@"^the database has no accounts and a user signs in through OIDC$")]
    public async Task FirstAccount()
    {
        Start(withAdmin: false);
        Assert.Equal(0, await AccountsAsync());
        driver.Server.Oidc.Claims = [.. _claims.Select(c => new Claim(c.Key, c.Value!))];
        _outcome = await _account.SignInWithProviderAsync();
    }

    [Then(@"^the new account is member of role `Administrator`$")]
    public async Task IsAdministrator()
    {
        using var scope = driver.Server.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True(await users.IsInRoleAsync((await BySubjectAsync())!, Roles.Administrator));
    }

    [When(@"^the user name claim is missing in the provider's response$")]
    public Task NoUserName()
    {
        _claims["preferred_username"] = null;
        return SignInAsync();
    }

    [Then(@"^the email claim is used as user name$")]
    public async Task EmailAsUserName() => Assert.Equal("anna@example.org", (await BySubjectAsync())!.UserName);

    [When(@"^the provider sends `email_verified` = false$")]
    public async Task Unverified()
    {
        _claims["email_verified"] = "false";
        await SignInAsync();
        // Without a user name claim the unverified email must not become the user name either.
        _claims["sub"] = "s-ben";
        _claims["preferred_username"] = null;
        using var other = new AccountClient(driver);
        await SignInAsync(other);
    }

    [Then(@"^the email claim is ignored: it is neither stored nor used as user name$")]
    public async Task EmailIgnored()
    {
        Assert.Null((await BySubjectAsync())!.Email);
        Assert.Null(await BySubjectAsync("s-ben"));
    }

    [When(@"^both the user name claim and the email claim are missing$")]
    public Task NeitherClaim()
    {
        _claims["preferred_username"] = null;
        _claims["email"] = null;
        return SignInAsync();
    }

    [Then(@"^no account is created, the user sees a sign-in error and a failed sign-in with reason `(\w+)` is recorded$")]
    public async Task MissingClaims(string reason)
    {
        Assert.False(_outcome!.SignedIn);
        Assert.True(_outcome.Shows("did not send a user name or email address"));
        Assert.Null(await BySubjectAsync());
        await FailedSignInAsync(reason);
    }

    [When(@"^a user signs in through OIDC whose subject is linked to an account$")]
    public async Task Returning()
    {
        await SignedInAsync();
        _claims["preferred_username"] = "anna.m";
        _claims["email"] = "anna.m@example.org";
        using var other = new AccountClient(driver);
        _outcome = await SignInAsync(other);
    }

    [Then(@"^that account is signed in, even if user name or email changed at the provider$")]
    public async Task SameAccount()
    {
        Assert.True(_outcome!.SignedIn);
        await using var db = await driver.DbAsync();
        Assert.Equal(1, await db.Users.CountAsync(u => u.LoginMethod == LoginMethod.Oidc));
    }

    [When(@"^a user signs in through OIDC for the first time and a local or LDAP account has the same user name or email$")]
    public async Task Conflict()
    {
        Start();
        await driver.CreateUserAsync("anna", [Permissions.BookResources], act: false);
        await SignInAsync();
    }

    [Then(@"^no account is created or changed, the user sees a message to contact an administrator, and a failed sign-in with reason `(\w+)` is recorded$")]
    public async Task ConflictRejected(string reason)
    {
        Assert.False(_outcome!.SignedIn);
        Assert.True(_outcome.Shows("already used by another account"));
        Assert.Null(await BySubjectAsync());
        await using var db = await driver.DbAsync();
        var local = await db.Users.SingleAsync(u => u.UserName == "anna");
        Assert.Equal((LoginMethod.Password, (string?)null), (local.LoginMethod, local.FirstName));
        await FailedSignInAsync(reason);
    }

    // --- Profile ---

    [When(@"^a linked user signs in and the provider returns a new last name$")]
    public async Task NewLastName()
    {
        await SignedInAsync();
        _claims["family_name"] = "Beispiel";
        using var other = new AccountClient(driver);
        await SignInAsync(other);
    }

    [Then(@"^the account's last name is the new value after sign-in$")]
    public async Task LastNameUpdated() => Assert.Equal("Beispiel", (await BySubjectAsync())!.LastName);

    [When(@"^the provider does not return the first name claim$")]
    public async Task NoFirstName()
    {
        await SignedInAsync();
        _claims["given_name"] = null;
        using var other = new AccountClient(driver);
        await SignInAsync(other);
    }

    [Then(@"^the stored first name stays unchanged$")]
    public async Task FirstNameKept() => Assert.Equal("Anna", (await BySubjectAsync())!.FirstName);

    private void MapStudentNumber()
    {
        _settings["Users:Attributes:0:Key"] = "student-number";
        _settings["Users:Attributes:0:Label"] = "Student number";
        _settings["Oidc:ClaimMapping:Attributes:student-number"] = "student_id";
    }

    [Given(@"^custom attribute `student-number` is mapped to claim `student_id` and stored as ""(\d+)""$")]
    public async Task MappedAndStored(string value)
    {
        MapStudentNumber();
        _claims["student_id"] = value;
        await SignedInAsync();
        Assert.Equal(value, await AttributeAsync("student-number"));
    }

    [When(@"^the user signs in and the provider returns no `student_id`$")]
    public async Task NoStudentId()
    {
        _claims["student_id"] = null;
        using var other = new AccountClient(driver);
        await SignInAsync(other);
    }

    [Then(@"^the account has no `student-number`$")]
    public async Task NoStudentNumber() => Assert.Null(await AttributeAsync("student-number"));

    [Given(@"^custom attribute `student-number` is mapped to claim `student_id`$")]
    public void Mapped() => MapStudentNumber();

    [When(@"^a user signs in and the provider returns `student_id` = ""(\d+)""$")]
    public Task ReturnsStudentId(string value)
    {
        _claims["student_id"] = value;
        return SignInAsync();
    }

    [Then(@"^the account's `student-number` is ""(\d+)""$")]
    public async Task HasStudentNumber(string value) => Assert.Equal(value, await AttributeAsync("student-number"));

    // --- Account pages ---

    [When(@"^an OIDC user opens the email page of their account settings$")]
    public async Task OpensEmailPage()
    {
        await SignedInAsync();
        _pages["email"] = WebUtility.HtmlDecode(await _account.GetStringAsync("/account/manage/email"));
    }

    [Then(@"^the email is shown read-only with a note that it is managed by the provider$")]
    public void EmailReadOnly()
    {
        Assert.Contains("managed by your sign-in provider", _pages["email"]);
        Assert.DoesNotContain("name=\"Input.NewEmail\"", _pages["email"]);
    }

    [When(@"^an OIDC user opens the change password or set password page$")]
    public async Task OpensPasswordPages()
    {
        await SignedInAsync();
        foreach (var path in new[] { "/account/manage/change-password", "/account/manage/set-password", "/account/manage" })
        {
            var response = await _account.GetAsync(path);
            _pages[path] = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        }
    }

    [Then(@"^the page shows that the password is managed by the provider and offers no form, and the account menu shows no password entry$")]
    public void PasswordManaged()
    {
        foreach (var path in new[] { "/account/manage/change-password", "/account/manage/set-password" })
        {
            Assert.Contains("password is managed by your sign-in provider", _pages[path]);
            Assert.DoesNotContain("name=\"Input.NewPassword\"", _pages[path]);
        }

        Assert.DoesNotContain("manage/change-password", _pages["/account/manage"]);
        Assert.DoesNotContain("manage/set-password", _pages["/account/manage"]);
    }

    [When(@"^an OIDC user opens the two-factor authentication pages$")]
    public async Task OpensTwoFactor()
    {
        await SignedInAsync();
        foreach (var path in new[] { "/account/manage/two-factor-authentication", "/account/manage/enable-authenticator" })
        {
            _pages[path] = (await _account.GetAsync(path)).Headers.Location?.OriginalString ?? "";
        }

        _pages["menu"] = WebUtility.HtmlDecode(await _account.GetStringAsync("/account/manage"));
    }

    [Then(@"^the user is sent to the profile page with a note that two-factor authentication is managed by the provider, and the account menu shows no two-factor entry$")]
    public void TwoFactorManaged()
    {
        foreach (var path in new[] { "/account/manage/two-factor-authentication", "/account/manage/enable-authenticator" })
        {
            Assert.EndsWith("/account/manage", _pages[path].Split('?')[0]);
        }

        Assert.DoesNotContain("manage/two-factor-authentication", _pages["menu"]);
    }

    [When(@"^someone requests a password reset for the email of an OIDC account$")]
    public async Task ResetForOidc()
    {
        await SignedInAsync();
        await driver.CreateUserAsync("ben", [Permissions.BookResources], act: false);
        driver.Server.Emails.Sent.Clear();
        using var visitor = new AccountClient(driver);
        _pages["oidc"] = (await visitor.PostAsync("/account/forgot-password", "forgot-password", new() { ["Input.Email"] = "anna@example.org" })).Location ?? "";
        _pages["unknown"] = (await visitor.PostAsync("/account/forgot-password", "forgot-password", new() { ["Input.Email"] = "nobody@example.org" })).Location ?? "";
    }

    [Then(@"^no reset email is sent and the page shows the same confirmation as for unknown addresses$")]
    public void NoResetEmail()
    {
        Assert.Empty(driver.Server.Emails.Sent);
        Assert.False(string.IsNullOrEmpty(_pages["oidc"]));
        Assert.Equal(_pages["unknown"], _pages["oidc"]);
    }

    [When(@"^an administrator edits an OIDC account in user management$")]
    public async Task AdminEdits()
    {
        await SignedInAsync();
        var user = (await BySubjectAsync())!;
        var input = new UserInput { UserName = user.UserName!, Email = "other@example.org", FirstName = "Other", LastName = "Name" };
        var admin = await driver.AdministratorAsync();
        _edit = await driver.WithAsync<UserAdminService, UserResult>(s => s.UpdateAsync(admin, user.Id, input));
    }

    [Then(@"^first name, last name and email are read-only$")]
    public async Task ReadOnly()
    {
        Assert.False(_edit!.Succeeded);
        var user = (await BySubjectAsync())!;
        Assert.Equal(("Anna", "Muster", "anna@example.org"), (user.FirstName, user.LastName, user.Email));
    }

    // --- Events and errors ---

    [When(@"^a user whose account is locked out completes sign-in at the provider$")]
    public async Task LockedOut()
    {
        await SignedInAsync();
        using (var scope = driver.Server.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByLoginAsync(OidcOptions.Scheme, "s-anna"))!;
            Assert.True((await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(10))).Succeeded);
        }

        _claims["family_name"] = "Beispiel";
        using var other = new AccountClient(driver);
        await SignInAsync(other);
    }

    [Then(@"^the lockout page is shown, the profile is not updated, and a locked-out event with method `Oidc` is recorded$")]
    public async Task LockoutShown()
    {
        Assert.EndsWith("/account/lockout", _outcome!.Location);
        Assert.Equal("Muster", (await BySubjectAsync())!.LastName);
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.Authentication.LockedOut);
        Assert.Equal(SignInMethods.Oidc, entry.Details[EventDetailKeys.Method]);
    }

    [When(@"^a user signs in through OIDC$")]
    public Task SignsIn() => SignInAsync();

    [Then(@"^a sign-in succeeded event with method `Oidc` and the user exists$")]
    public async Task SucceededEvent()
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.Authentication.SignInSucceeded);
        Assert.Equal(("anna", SignInMethods.Oidc), (entry.ActorName, entry.Details[EventDetailKeys.Method]));
    }

    [When(@"^the provider redirects back with an error$")]
    public async Task ProviderError()
    {
        Start();
        driver.Server.Oidc.Error = "access_denied";
        // Without a sign-in page to start from, the sign-in page itself starts the challenge.
        _outcome = _settings.ContainsKey("Accounts:AllowLocalSignIn")
            ? (await _account.OpenAsync("/account/login")).Outcome
            : await _account.SignInWithProviderAsync();
    }

    [Then(@"^the login page shows an error and a failed sign-in with method `Oidc` and reason `(\w+)` is recorded$")]
    public async Task ErrorShown(string reason)
    {
        Assert.EndsWith("/account/login", _outcome!.Location);
        Assert.True(_outcome.Shows("reported an error"));
        await FailedSignInAsync(reason);
    }

    // --- OIDC as the only sign-in method ---

    private (FormOutcome Outcome, List<string> Paths)? _opened;

    /// <summary>Local sign-in off, LDAP off, OIDC enabled; the stand-in provider replaces the configured one.</summary>
    [Given(@"^OIDC is the only sign-in method$")]
    public void OidcOnly()
    {
        foreach (var (key, value) in Slotter.Tests.Authentication.OidcSignInFactory.OidcOnly)
        {
            _settings[key] = value;
        }
    }

    /// <summary>Over HTTP, following the redirects; the stand-in provider signs in on its challenge without a page of its own.</summary>
    [When(@"^a visitor who is not signed in opens `([^`]+)`$")]
    public async Task VisitorOpens(string path)
    {
        Start();
        driver.Server.Oidc.Claims = [.. _claims.Where(c => c.Value is not null).Select(c => new Claim(c.Key, c.Value!))];
        _opened = await _account.OpenAsync(path);
    }

    /// <summary>
    /// The sign-in page answered with the provider's challenge: the stand-in provider took over at once and returned to the callback,
    /// so no sign-in page was rendered.
    /// </summary>
    [Then(@"^the provider's sign-in page is shown$")]
    public void ProviderPageShown()
    {
        var paths = _opened!.Value.Paths;
        var login = paths.FindIndex(p => p.Contains("/account/login", StringComparison.Ordinal));
        Assert.True(login >= 0, $"Not sent to sign-in: {string.Join(" > ", paths)}");
        Assert.StartsWith("/account/external-login", new Uri(new Uri("https://localhost"), paths[login + 1]).AbsolutePath);
    }

    [Then(@"^after signing in at the provider the user is on `([^`]+)`$")]
    public void UserIsOn(string path)
    {
        Assert.Equal(path, _opened!.Value.Outcome.Location);
        Assert.True(_opened.Value.Outcome.SignedIn);
    }

    [Then(@"^the sign-in page shows the error and the provider's button and no local sign-in form$")]
    public void ErrorWithButton()
    {
        Assert.EndsWith("/account/login", _outcome!.Location);
        Assert.True(_outcome.Shows("reported an error"));
        Assert.Contains("value=\"oidc\"", _outcome.Html);
        Assert.DoesNotContain("type=\"password\"", _outcome.Html);
    }

    [Given(@"^""(\w+)"" is signed in through OIDC$")]
    public async Task SignedInThroughOidc(string userName)
    {
        _claims["sub"] = $"s-{userName}";
        _claims["preferred_username"] = userName;
        _claims["email"] = $"{userName}@example.org";
        await VisitorOpens("/account/manage");
        Assert.True(_opened!.Value.Outcome.SignedIn, "The OIDC sign-in failed.");
    }

    private HttpResponseMessage? _signOut;

    [When(@"^""(\w+)"" logs out$")]
    public async Task LogsOut(string userName) => _signOut = await _account.PostSignOutAsync("bookings");

    [Then(@"^`([^`]+)` is shown and ""(\w+)"" is not signed in$")]
    public async Task ShownAndSignedOut(string path, string userName)
    {
        Assert.Equal(HttpStatusCode.Redirect, _signOut!.StatusCode);
        Assert.Equal(path, new Uri(new Uri("https://localhost"), _signOut.Headers.Location!).AbsolutePath);
        Assert.False(_account.HasSessionCookie, $"\"{userName}\" is still signed in.");
        Assert.Equal(HttpStatusCode.OK, (await _account.GetAsync(path)).StatusCode);
    }
}
