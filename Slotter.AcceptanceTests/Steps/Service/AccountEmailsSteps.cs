using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Email;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Account emails, triggered through the account forms over HTTP (<see cref="AccountClient"/>) or through
/// <see cref="UserAdminService"/>. The test server sets <c>App:PublicUrl</c> to <c>https://slotter.example.org</c>.
/// </summary>
[Binding]
[Scope(Feature = "account-emails")]
public sealed partial class AccountEmailsSteps(SlotterDriver driver) : IDisposable
{
    private const string PublicUrl = "https://slotter.example.org/";
    private readonly AccountClient _visitor = new(driver);
    private FormOutcome? _outcome;
    private readonly Dictionary<string, string?> _pages = [];

    public void Dispose() => _visitor.Dispose();

    private EmailMessage Sent(string email, string type) =>
        driver.Server.Emails.Sent.Single(m => m.To.Address == email && m.Type == type);

    private static string Link(EmailMessage message) => message.Link();

    private async Task RegisterAsync(string email)
    {
        await driver.AdministratorAsync();
        driver.Server.Emails.Sent.Clear();
        _outcome = await _visitor.PostAsync("/account/register", "register", new()
        {
            ["Input.Email"] = email,
            ["Input.Password"] = SlotterDriver.Password,
            ["Input.ConfirmPassword"] = SlotterDriver.Password,
        });
    }

    private async Task<string?> RequestResetAsync(string email)
    {
        await driver.AdministratorAsync();
        driver.Server.Emails.Sent.Clear();
        return (await _visitor.PostAsync("/account/forgot-password", "forgot-password", new() { ["Input.Email"] = email })).Location;
    }

    private async Task<UserResult> CreateAsync(string userName, string? firstName, string? password)
    {
        var admin = await driver.AdministratorAsync();
        driver.Server.Emails.Sent.Clear();
        var result = await driver.WithAsync<UserAdminService, UserResult>(s => s.CreateAsync(admin,
            new UserInput { UserName = userName, Email = $"{userName}@example.org", FirstName = firstName, LastName = "Example" }, password));
        Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(i => i.Code)));
        return result;
    }

    // --- Templates ---

    [Given(@"^the UI language is German$")]
    public void German() => _visitor.Headers.AcceptLanguage.ParseAdd("de");

    [When(@"^a user registers$")]
    public Task UserRegisters() => RegisterAsync("anna@example.org");

    [Then(@"^the confirmation email has a German subject and text$")]
    public void GermanEmail()
    {
        var mail = Sent("anna@example.org", EmailTypes.ConfirmEmail);
        var subject = SlotterDriver.TextIn("de", "Email_ConfirmEmail_Subject");
        Assert.StartsWith(subject[..subject.IndexOf('{')], mail.Subject);
        var body = SlotterDriver.TextIn("de", "Email_ConfirmEmail_Body");
        Assert.StartsWith(body[..body.IndexOf('{')], mail.TextBody);
    }

    [When(@"^an invitation is sent to a user with first name ""([^""]+)""$")]
    public Task InvitationWithName(string firstName) => CreateAsync("ann", firstName, password: null);

    [Then(@"^the HTML body shows the name as text, not as markup$")]
    public void NameAsText()
    {
        var mail = Sent("ann@example.org", EmailTypes.Invitation);
        Assert.Contains("&lt;b&gt;Ann&lt;/b&gt;", mail.HtmlBody);
        Assert.DoesNotContain("<b>Ann</b>", mail.HtmlBody);
    }

    // --- Instance URL ---

    [Given(@"^`App:PublicUrl` is `([^`]+)`$")]
    public void PublicUrlIs(string url) => Assert.Equal(PublicUrl, url);

    [When(@"^a password reset is requested with Host header `([^`]+)`$")]
    public async Task ResetWithHost(string host)
    {
        await driver.CreateUserAsync("anna", [Permissions.BookResources], act: false);
        _visitor.Headers.Host = host;
        await RequestResetAsync("anna@example.org");
    }

    [Then(@"^the reset link in the email points to `([^`]+)`$")]
    public void ResetLinkPointsTo(string url) =>
        Assert.StartsWith(url + "?", Link(Sent("anna@example.org", EmailTypes.PasswordReset)));

    // --- Confirmation ---

    [Given(@"^email is enabled$")]
    public void EmailEnabled() => Assert.True(driver.Server.Emails.Succeed);

    [When(@"^""([^""]+)"" registers$")]
    public Task Registers(string email) => RegisterAsync(email);

    [Then(@"^a confirmation email with a link to `([^`]+)` is sent to ""([^""]+)""$")]
    public void ConfirmationEmail(string path, string email) =>
        Assert.StartsWith(new Uri(new Uri(PublicUrl), path).AbsoluteUri + "?", Link(Sent(email, EmailTypes.ConfirmEmail)));

    [Then(@"^the confirmation page shows ""check your email"" without a link$")]
    public async Task CheckYourEmail()
    {
        var page = await _visitor.GetStringAsync(_outcome!.Location!);
        Assert.Contains(System.Net.WebUtility.HtmlEncode(SlotterDriver.TextIn("en", "RegisterConfirmation_CheckEmail")), page);
        Assert.DoesNotContain("confirm-email?", page);
    }

    [When(@"^the user opens the link from the email$")]
    public async Task OpensLink()
    {
        await RegisterAsync("anna@example.org");
        var link = Link(Sent("anna@example.org", EmailTypes.ConfirmEmail));
        _pages["confirm"] = await _visitor.GetStringAsync(link[(PublicUrl.Length - 1)..]);
    }

    [Then(@"^the email address is confirmed and the user can sign in$")]
    public async Task Confirmed()
    {
        Assert.Contains(System.Net.WebUtility.HtmlEncode(SlotterDriver.TextIn("en", "ConfirmEmail_Success")), _pages["confirm"]);
        await using (var db = await driver.DbAsync())
        {
            Assert.True(await db.Users.Where(u => u.Email == "anna@example.org").Select(u => u.EmailConfirmed).SingleAsync());
        }

        using var client = new AccountClient(driver);
        Assert.True((await client.SignInAsync("anna@example.org", SlotterDriver.Password)).SignedIn);
    }

    // --- Password reset ---

    /// <summary>The account named after the local part of <paramref name="email"/>, with that email.</summary>
    private async Task AccountAsync(string email)
    {
        var userName = email.Split('@')[0];
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        await driver.UpdateUserAsync(userName, u => u.Email = email);
    }

    /// <summary>Runs <paramref name="request"/> with the clock moved back, then forgets the emails it sent.</summary>
    private async Task AgoAsync(int minutes, Func<Task> request)
    {
        await driver.Server.AtAsync(driver.MinutesAgo(minutes), request);
        Assert.NotEmpty(driver.Server.Emails.Sent);
        driver.Server.Emails.Sent.Clear();
    }

    [When(@"^""((?!nobody@)[^""]+)"" requests a password reset$")]
    public async Task RequestsReset(string email)
    {
        await AccountAsync(email);
        _pages["result"] = await RequestResetAsync(email);
        ExpectResetConfirmation();
    }

    [Given(@"^""([^""]+)"" requested a password reset (\d+) minutes? ago$")]
    public async Task RequestedResetAgo(string email, int minutes)
    {
        await AccountAsync(email);
        await AgoAsync(minutes, () => RequestResetAsync(email));
    }

    [Then(@"^an email with a reset link is sent to ""([^""]+)""$")]
    public void ResetSent(string email) =>
        Assert.StartsWith(PublicUrl + "account/reset-password?code=", Link(Sent(email, EmailTypes.PasswordReset)));

    [Given(@"^""(\w+)"" has the preferred language (English|German)$")]
    public async Task PreferredLanguage(string userName, string language)
    {
        await AccountAsync($"{userName}@example.org");
        await driver.SetPreferredCultureAsync(userName, SlotterDriver.CultureOf(language));
    }

    [When(@"^a password reset is requested for ""(\w+)""$")]
    public async Task ResetRequestedFor(string userName)
    {
        _pages["result"] = await RequestResetAsync($"{userName}@example.org");
        ExpectResetConfirmation();
    }

    [Then(@"^the password reset email to ""(\w+)"" is (English|German)$")]
    public void ResetIn(string userName, string language) =>
        EmailLanguage.Expect(Sent($"{userName}@example.org", EmailTypes.PasswordReset), language);

    [When(@"^""(nobody@[^""]+)"" requests a password reset$")]
    public async Task UnknownRequestsReset(string email)
    {
        _pages["result"] = await RequestResetAsync(email);
        ExpectResetConfirmation();
    }

    [When(@"^the address of an OIDC account requests a password reset$")]
    public async Task OidcRequestsReset()
    {
        await driver.CreateUserAsync("olga", [Permissions.BookResources], act: false);
        await driver.UpdateUserAsync("olga", u => u.LoginMethod = LoginMethod.Oidc);
        _pages["result"] = await RequestResetAsync("olga@example.org");
        ExpectResetConfirmation();
    }

    /// <summary>Checks the answer page that the When step stored: the reset confirmation page or the resend message.</summary>
    [Then(@"^no email is sent and the page shows the same confirmation message$")]
    public void NoEmailSameMessage()
    {
        Assert.Empty(driver.Server.Emails.Sent);
        _sameAnswer!();
    }

    private Action? _sameAnswer;

    private void ExpectResetConfirmation() => _sameAnswer = () => Assert.EndsWith("account/forgot-password-confirmation", _pages["result"]);

    // --- Confirmation requested again ---

    private async Task<string> RequestConfirmationAsync(string email)
    {
        // The first account becomes administrator; create it before the visitor's account (as RegisterAsync does).
        await driver.AdministratorAsync();
        driver.Server.Emails.Sent.Clear();
        var outcome = await _visitor.PostAsync("/account/resend-email-confirmation", "resend-email-confirmation", new() { ["Input.Email"] = email });
        return System.Net.WebUtility.HtmlDecode(outcome.Html);
    }

    [Given(@"^the unconfirmed account ""([^""]+)"" requested a new confirmation email (\d+) minutes? ago$")]
    public async Task UnconfirmedRequestedAgo(string email, int minutes)
    {
        await AccountAsync(email);
        await driver.UpdateUserAsync(email.Split('@')[0], u => u.EmailConfirmed = false);
        await AgoAsync(minutes, () => RequestConfirmationAsync(email));
    }

    [Given(@"^""([^""]+)"" registered (\d+) minutes? ago$")]
    public Task RegisteredAgo(string email, int minutes) => AgoAsync(minutes, () => RegisterAsync(email));

    [When(@"^""([^""]+)"" requests a new confirmation email$")]
    public async Task RequestsConfirmation(string email)
    {
        var page = await RequestConfirmationAsync(email);
        _sameAnswer = () => Assert.Contains(SlotterDriver.TextIn("en", "Common_VerificationEmailSent"), page);
    }

    // --- Invitation ---

    [When(@"^an administrator creates account ""(\w+)"" without password and chooses to notify$")]
    public Task CreatesWithoutPassword(string userName) => CreateAsync(userName, null, password: null);

    [Then(@"^""(\w+)"" receives an invitation with a link to set a password$")]
    public void InvitationToSetPassword(string userName) =>
        Assert.StartsWith(PublicUrl + "account/reset-password?code=", Link(Sent($"{userName}@example.org", EmailTypes.Invitation)));

}
