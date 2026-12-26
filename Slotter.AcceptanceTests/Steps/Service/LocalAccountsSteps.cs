using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Tests.Web;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Local accounts through the account forms over HTTP (<see cref="AccountClient"/>), one browser session per step class. Accounts
/// arranged by steps have the password "Secret-123" and the email "{name}@example.org".
/// </summary>
[Binding]
[Scope(Feature = "local-accounts")]
public sealed class LocalAccountsSteps(SlotterDriver driver, ServiceSteps service) : IDisposable
{
    private const string NewPassword = "Changed-456";
    private AccountClient _account = new(driver);
    private FormOutcome? _outcome;
    private readonly List<FormOutcome> _outcomes = [];
    private string? _download;
    private string? _page;
    private string? _changedBy;

    public void Dispose() => _account.Dispose();

    private async Task UserAsync(string userName)
    {
        await driver.AdministratorAsync();
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }
    }

    private async Task<FormOutcome> RegisterAsync(string email, string password = SlotterDriver.Password)
    {
        await driver.AdministratorAsync();
        return _outcome = await _account.PostAsync("/account/register", "register",
            new() { ["Input.Email"] = email, ["Input.Password"] = password, ["Input.ConfirmPassword"] = password });
    }

    private async Task<FormOutcome> SignInAsync(string login, string password = SlotterDriver.Password)
    {
        _outcome = await _account.SignInAsync(login, password);
        _outcomes.Add(_outcome);
        return _outcome;
    }

    private async Task<T> WithUsersAsync<T>(Func<UserManager<ApplicationUser>, Task<T>> action)
    {
        using var scope = driver.Server.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
    }

    private async Task<ApplicationUser?> FindAsync(string userName)
    {
        await using var db = await driver.DbAsync();
        return await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.UserName == userName);
    }

    private void ExpectInvalid()
    {
        Assert.False(_outcome!.SignedIn, "The sign-in succeeded.");
        Assert.True(_outcome.Shows(SlotterDriver.TextIn("en", "Login_Invalid")));
    }

    /// <summary>Signs <paramref name="userName"/> in, as the user would on the sign-in page.</summary>
    private async Task SignedInAsync(string userName)
    {
        await UserAsync(userName);
        Assert.True((await SignInAsync(userName)).SignedIn);
    }

    // --- Registration ---

    [Given(@"^""([^""]+)"" registered and did not confirm the address$")]
    public async Task Unconfirmed(string email) => Assert.Equal(HttpStatusCode.Redirect, (await RegisterAsync(email)).Status);

    [When(@"^she signs in with the correct password$")]
    public Task SheSignsIn() => SignInAsync("anna@example.org");

    [Then(@"^the sign-in is rejected with the invalid sign-in message$")]
    public void RejectedInvalid() => ExpectInvalid();

    [When(@"^a visitor registers with password ""([^""]+)""$")]
    public Task WeakPassword(string password) => RegisterAsync("anna@example.org", password);

    [Then(@"^the registration is rejected naming the missing digit, uppercase letter and special character$")]
    public async Task WeakRejected()
    {
        Assert.Equal(HttpStatusCode.OK, _outcome!.Status);
        foreach (var key in new[] { "IdentityError_PasswordRequiresDigit", "IdentityError_PasswordRequiresUpper", "IdentityError_PasswordRequiresNonAlphanumeric" })
        {
            Assert.True(_outcome.Shows(SlotterDriver.TextIn("en", key)), $"{key} is not shown.");
        }

        Assert.Null(await FindAsync("anna@example.org"));
    }

    // --- Sign-in ---

    // --- Authenticator app ---

    [When(@"^local user ""(\w+)"" opens `(/account/manage/enable-authenticator)`$")]
    public async Task OpensAuthenticatorPage(string userName, string path)
    {
        await SignedInAsync(userName);
        _page = await _account.GetStringAsync(path);
    }

    /// <summary>The key is offered as <c>otpauth://totp/{issuer}:{email}?…&amp;issuer={issuer}</c> for the QR code.</summary>
    [Then(@"^the offered key names ""([^""]+)"" as issuer$")]
    public void OfferedKeyIssuer(string issuer)
    {
        var encoded = Uri.EscapeDataString(issuer);
        Assert.Contains($"data-url=\"otpauth://totp/{encoded}:", _page);
        Assert.Contains($"&amp;issuer={encoded}&amp;", _page);
    }

    [Given(@"^the local account ""(\w+)"" with email ""([^""]+)""$")]
    public Task LocalAccount(string userName, string email) => UserAsync(userName);

    [When(@"^the user enters ""([^""]+)"" and the correct password$")]
    public Task EntersEmail(string email) => SignInAsync(email);

    [Then(@"^""(\w+)"" is signed in$")]
    public async Task IsSignedIn(string userName)
    {
        Assert.True(_outcome!.SignedIn, $"Not signed in: {_outcome.Status} {_outcome.Location}");
        var page = await _account.GetStringAsync("/account/manage");
        Assert.Contains(userName, page);
    }

    // --- Local sign-in turned off ---

    [Then(@"^""(\w+)"" is not signed in$")]
    public void IsNotSignedIn(string userName) => Assert.False(_outcome!.SignedIn, $"\"{userName}\" is signed in.");

    /// <summary>The fallback is on by default; LDAP is enabled by the setting step for <c>Accounts:AllowLocalSignIn</c>.</summary>
    [Given(@"^a local account ""(\w+)"" that is not in the directory and the fallback is on$")]
    public Task LocalAccountNotInDirectory(string userName) => UserAsync(userName);

    [When(@"^""(\w+)"" signs in with the local password$")]
    public Task SignsInWithLocalPassword(string userName) => SignInAsync(userName);

    /// <summary>Posts the reset form directly, as a client could; the antiforgery token comes from the sign-in page.</summary>
    [When(@"^someone requests a password reset for ""([^""]+)""$")]
    public async Task RequestsReset(string email)
    {
        await driver.AdministratorAsync();
        driver.Server.Emails.Sent.Clear();
        _outcome = await _account.PostAsync("/account/forgot-password", "forgot-password", new() { ["Input.Email"] = email }, "/account/login");
    }

    [Then(@"^no email is sent$")]
    public void NoEmail() => Assert.Empty(driver.Server.Emails.Sent);

    /// <summary>The setting step for <c>Accounts:AllowLocalSignIn</c> already enabled LDAP against the fake directory.</summary>
    [Given(@"^`Ldap:Enabled` is true$")]
    public void LdapEnabled() => driver.Configure("Ldap:Enabled", "true");

    [Then(@"^the page shows the user name and password form but no link to password reset, registration or resending the confirmation email$")]
    public async Task DirectoryFormOnly()
    {
        var page = await driver.PageAsync();
        await Microsoft.Playwright.Assertions.Expect(page.GetByLabel(driver.Text("Field_Password"), new() { Exact = true })).ToBeVisibleAsync();
        await Microsoft.Playwright.Assertions.Expect(page.Locator(
            "main a[href*='account/forgot-password'], main a[href*='account/register'], main a[href*='account/resend-email-confirmation']"))
            .ToHaveCountAsync(0);
    }

    private Exception? _startup;

    [When(@"^`Oidc:Enabled` and `Ldap:Enabled` are false$")]
    public void NoOtherMethod()
    {
        using var app = new SlotterWebFactory(new Dictionary<string, string>
        {
            ["Accounts:AllowLocalSignIn"] = "false", ["Oidc:Enabled"] = "false", ["Ldap:Enabled"] = "false",
        });
        _startup = Record.Exception(() => app.Services);
    }

    [Then(@"^startup fails with a configuration error naming the setting$")]
    public void StartupFails()
    {
        Assert.NotNull(_startup);
        Assert.Contains("Accounts:AllowLocalSignIn", _startup.ToString());
    }

    [When(@"^someone signs in as ""(\w+)""$")]
    public async Task SignsInAs(string userName)
    {
        await driver.AdministratorAsync();
        await SignInAsync(userName);
    }

    [Then(@"^the invalid sign-in message is shown and a ""sign-in failed"" event with the entered name is recorded$")]
    public async Task InvalidAndRecorded()
    {
        ExpectInvalid();
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.Authentication.SignInFailed);
        Assert.Equal("nobody", entry.Details[EventDetailKeys.UserName]);
    }

    // --- Two-factor authentication ---

    /// <summary>The current authenticator code (RFC 6238: HMAC-SHA1, 30 s, 6 digits) for <paramref name="key"/> at the app's clock.</summary>
    private string Code(string key, int offset = 0)
    {
        // Identity checks authenticator codes against the real time, not the app's TimeProvider.
        var step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30 + offset;
        var counter = BitConverter.GetBytes(step);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(counter);
        }

        var hash = HMACSHA1.HashData(Base32(key), counter);
        var start = hash[^1] & 0x0f;
        var value = ((hash[start] & 0x7f) << 24) | (hash[start + 1] << 16) | (hash[start + 2] << 8) | hash[start + 3];
        return (value % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static byte[] Base32(string text)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(text.Trim('=').ToUpperInvariant().Select(c => Convert.ToString(alphabet.IndexOf(c), 2).PadLeft(5, '0')));
        return [.. Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2))];
    }

    private string? _key;

    [Given(@"^""(\w+)"" turned on two-factor authentication$")]
    public async Task TwoFactorOn(string userName)
    {
        await UserAsync(userName);
        _key = await WithUsersAsync(async users =>
        {
            var user = (await users.FindByNameAsync(userName))!;
            await users.ResetAuthenticatorKeyAsync(user);
            await users.SetTwoFactorEnabledAsync(user, true);
            return (await users.GetAuthenticatorKeyAsync(user))!;
        });
    }

    private async Task<FormOutcome> CodeAsync(string code, bool remember = false)
    {
        _outcome = await _account.PostAsync("/account/login-with-2fa", "login-with-2fa",
            new() { ["Input.TwoFactorCode"] = code, ["Input.RememberMachine"] = remember ? "true" : "false" });
        _outcomes.Add(_outcome);
        return _outcome;
    }

    [When(@"^""(\w+)"" enters the password and a valid code from the app$")]
    public async Task PasswordAndCode(string userName)
    {
        var password = await SignInAsync(userName);
        Assert.False(password.SignedIn);
        Assert.Contains("login-with-2fa", password.Location);
        await CodeAsync(Code(_key!));
    }

    [When(@"^""(\w+)"" enters (\d+) wrong codes in a row$")]
    public async Task WrongCodes(string userName, int count)
    {
        await TwoFactorOn(userName);
        await SignInAsync(userName);
        for (var i = 0; i < count; i++)
        {
            await CodeAsync("000000" == Code(_key!) ? "111111" : "000000");
        }
    }

    [Then(@"^""(\w+)"" sees the lockout page and cannot sign in for (\d+) minutes$")]
    public async Task LockedOut(string userName, int minutes)
    {
        Assert.EndsWith("account/lockout", _outcome!.Location);
        var until = driver.Server.Services.GetRequiredService<TimeProvider>().GetUtcNow().AddMinutes(minutes);
        driver.Server.SetLocal(TimeZoneInfo.ConvertTimeFromUtc(until.AddSeconds(-5).UtcDateTime, TimeZoneInfo.FindSystemTimeZoneById(SlotterServer.TimeZone)));
        using (var second = new AccountClient(driver))
        {
            Assert.EndsWith("account/lockout", (await second.SignInAsync(userName, SlotterDriver.Password)).Location);
        }

        driver.Server.SetLocal(TimeZoneInfo.ConvertTimeFromUtc(until.AddSeconds(5).UtcDateTime, TimeZoneInfo.FindSystemTimeZoneById(SlotterServer.TimeZone)));
        using var third = new AccountClient(driver);
        Assert.Contains("login-with-2fa", (await third.SignInAsync(userName, SlotterDriver.Password)).Location);
    }

    [Given(@"^""(\w+)"" chose ""remember this machine"" at the last sign-in$")]
    public async Task Remembered(string userName)
    {
        await TwoFactorOn(userName);
        await SignInAsync(userName);
        Assert.True((await CodeAsync(Code(_key!), remember: true)).SignedIn);
        await _account.SignOutAsync();
        Assert.False(_account.HasSessionCookie, "Still signed in after signing out.");
    }

    [When(@"^""(\w+)"" signs in again on the same browser with the password$")]
    public Task SignsInAgain(string userName) => SignInAsync(userName);

    [Then(@"^""(\w+)"" is signed in without a code$")]
    public Task WithoutCode(string userName) => IsSignedIn(userName);

    // --- Account settings ---

    [When(@"^""(\w+)"" enters ""([^""]+)"" on the email page$")]
    public async Task ChangesEmail(string userName, string email)
    {
        await SignedInAsync(userName);
        driver.Server.Emails.Sent.Clear();
        await _account.PostAsync("/account/manage/email", "change-email", new() { ["Input.NewEmail"] = email });
    }

    [Then(@"^a confirmation link is sent to ""([^""]+)"" and the email stays ""([^""]+)"" until it is opened$")]
    public async Task ConfirmationSent(string email, string current)
    {
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == email);
        Assert.Contains("/account/confirm-email-change", mail.TextBody);
        Assert.Equal(current, (await FindAsync("ben"))!.Email);
    }

    [Given(@"^the local account ""([^""]+@[^""]+)"" with email ""([^""]+)""$")]
    public async Task LocalAccountNamedByEmail(string userName, string email)
    {
        await driver.AdministratorAsync();
        Assert.True(await WithUsersAsync(async users =>
            (await users.CreateAsync(new ApplicationUser { UserName = userName, Email = email, EmailConfirmed = true }, SlotterDriver.Password)).Succeeded));
    }

    [Given(@"^the local account ""(\w+)"" with email ""([^""]+)"" and an account with user name ""([^""]+)""$")]
    public async Task LocalAccountAndUserName(string userName, string email, string otherUserName)
    {
        await UserAsync(userName);
        Assert.Equal(email, (await FindAsync(userName))!.Email);
        Assert.True(await WithUsersAsync(async users => (await users.CreateAsync(new ApplicationUser { UserName = otherUserName })).Succeeded));
    }

    [When(@"^""([^""]+)"" opens the confirmation link for ""([^""]+)""$")]
    public async Task OpensChangeLink(string userName, string email)
    {
        if (!userName.Contains('@'))
        {
            await UserAsync(userName);
        }

        Assert.True((await SignInAsync(userName)).SignedIn);
        _changedBy = userName;
        driver.Server.Emails.Sent.Clear();
        await _account.PostAsync("/account/manage/email", "change-email", new() { ["Input.NewEmail"] = email });
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == email && m.Type == EmailTypes.ConfirmEmail);
        var link = new Uri(mail.Link());
        _page = WebUtility.HtmlDecode(await _account.GetStringAsync(link.PathAndQuery));
    }

    [Then(@"^the email of ""(\w+)"" is ""([^""]+)"" and the user name is still ""\1""$")]
    public async Task EmailChangedUserNameKept(string userName, string email) =>
        Assert.Equal(email, (await FindAsync(userName))!.Email);

    [Then(@"^user name and email of the account are ""([^""]+)""$")]
    public async Task UserNameFollowsEmail(string email)
    {
        Assert.Equal(email, (await FindAsync(email))?.Email);
        Assert.Null(await FindAsync(_changedBy!));
    }

    [Then(@"^the page says the address is in use and the email of ""(\w+)"" stays ""([^""]+)""$")]
    public async Task AddressInUse(string userName, string email)
    {
        Assert.Contains(SlotterDriver.TextIn("en", "ConfirmEmailChange_InUse"), _page);
        Assert.Equal(email, (await FindAsync(userName))!.Email);
    }

    [When(@"^""(\w+)"" enters the current and a new valid password$")]
    public async Task ChangesPassword(string userName)
    {
        await SignedInAsync(userName);
        await _account.PostAsync("/account/manage/change-password", "change-password",
            new() { ["Input.OldPassword"] = SlotterDriver.Password, ["Input.NewPassword"] = NewPassword, ["Input.ConfirmPassword"] = NewPassword });
    }

    [Then(@"^the new password works and the old one does not$")]
    public async Task NewPasswordWorks()
    {
        using (var old = new AccountClient(driver))
        {
            Assert.False((await old.SignInAsync("ben", SlotterDriver.Password)).SignedIn);
        }

        using var changed = new AccountClient(driver);
        Assert.True((await changed.SignInAsync("ben", NewPassword)).SignedIn);
    }

    [When(@"^""(\w+)"" downloads the personal data$")]
    public async Task Downloads(string userName)
    {
        await SignedInAsync(userName);
        await driver.SetNameAsync(userName, "Ben", "Example");
        var response = await _account.PostRawAsync("/account/manage/download-personal-data", "/account/manage/personal-data");
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        _download = await response.Content.ReadAsStringAsync();
    }

    [Then(@"^a JSON file with the user name, email, names and attribute values of ""(\w+)"" is downloaded$")]
    public void Downloaded(string userName)
    {
        var data = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(_download!)!;
        Assert.Equal(userName, data["UserName"]);
        Assert.Equal($"{userName}@example.org", data["Email"]);
        Assert.Equal(("Ben", "Example"), (data["FirstName"], data["LastName"]));
    }

    [Given(@"^""(\w+)"" accepted the terms of use and confirmed the privacy policy at registration$")]
    public async Task AcceptedAtRegistration(string userName)
    {
        await UserAsync(userName);
        await driver.UpdateUserAsync(userName, user =>
        {
            user.TermsAcceptedAt = new DateTime(2029, 3, 1, 8, 30, 0, DateTimeKind.Utc);
            user.PrivacyPolicyConfirmedAt = new DateTime(2029, 3, 1, 8, 31, 0, DateTimeKind.Utc);
        });
    }

    [Then(@"^the JSON file contains the times ""(\w+)"" accepted the terms of use and confirmed the privacy policy$")]
    public async Task DownloadedTimes(string userName)
    {
        var data = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(_download!)!;
        var user = (await FindAsync(userName))!;
        Assert.Equal(user.TermsAcceptedAt!.Value, DateTime.Parse(data["TermsAcceptedAt"], null, System.Globalization.DateTimeStyles.RoundtripKind));
        Assert.Equal(user.PrivacyPolicyConfirmedAt!.Value,
            DateTime.Parse(data["PrivacyPolicyConfirmedAt"], null, System.Globalization.DateTimeStyles.RoundtripKind));
        Assert.Equal(new DateTime(2029, 3, 1, 8, 30, 0, DateTimeKind.Utc), user.TermsAcceptedAt);
    }

    [When(@"^""(\w+)"" confirms the deletion with a wrong password$")]
    public async Task DeletesWithWrongPassword(string userName)
    {
        await SignedInAsync(userName);
        _outcome = await _account.PostAsync("/account/manage/delete-personal-data", "delete-user", new() { ["Input.Password"] = "Wrong-123" });
    }

    [Then(@"^the account remains and the page says the password is incorrect$")]
    public async Task AccountRemains()
    {
        Assert.NotNull(await FindAsync("ben"));
        Assert.True(_outcome!.Shows(SlotterDriver.TextIn("en", "DeletePersonalData_IncorrectPassword")));
    }
}
