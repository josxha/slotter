using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Tests.Web;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// LDAP sign-in through the sign-in form against a fake directory (<see cref="SlotterServer.Ldap"/>). LDAP is enabled with the
/// fallback to local accounts on; directory users have the password "Directory-1", local accounts "Secret-123".
/// </summary>
[Binding]
[Scope(Feature = "ldap-sign-in")]
public sealed class LdapSignInSteps(SlotterDriver driver) : IDisposable
{
    private const string DirectoryPassword = "Directory-1";
    private const string LocalPassword = "Secret-123";
    private readonly AccountClient _account = new(driver);
    private readonly Dictionary<string, string> _settings = new()
    {
        ["Ldap:Enabled"] = "true",
        ["Ldap:Host"] = "ldap.example.org",
        ["Ldap:BaseDn"] = "dc=example,dc=org",
    };

    private FormOutcome? _outcome;
    private Exception? _startup;
    private readonly List<FormOutcome> _outcomes = [];

    public void Dispose() => _account.Dispose();

    private void Start()
    {
        if (driver.HasServerStarted)
        {
            return;
        }

        foreach (var (key, value) in _settings)
        {
            driver.Configure(key, value);
        }

        _ = driver.Server;
    }

    private void Directory(string uid, string? mail = "default", string lastName = "Doe", string? group = null)
    {
        Start();
        driver.Server.Ldap.Add(uid, DirectoryPassword, new Dictionary<string, string?>
        {
            ["givenName"] = "Jane",
            ["sn"] = lastName,
            ["mail"] = mail == "default" ? $"{uid}@example.org" : mail,
            ["employeeNumber"] = "4711",
            ["memberOf"] = group,
        });
    }

    private async Task<FormOutcome> SignInAsync(string login, string password)
    {
        Start();
        // The first account becomes administrator; the directory users are not meant to.
        await driver.AdministratorAsync();
        _outcome = await _account.SignInAsync(login, password);
        _outcomes.Add(_outcome);
        return _outcome;
    }

    private async Task LocalAsync(string userName)
    {
        Start();
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
    }

    private async Task<ApplicationUser?> AccountAsync(string userName)
    {
        await using var db = await driver.DbAsync();
        return await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.UserName == userName);
    }

    private async Task<string?> AttributeAsync(string userName, string key)
    {
        await using var db = await driver.DbAsync();
        var id = (await AccountAsync(userName))!.Id;
        return await db.UserAttributeValues.Where(v => v.UserId == id && v.Key == key).Select(v => v.Value).SingleOrDefaultAsync();
    }

    private void ExpectSignedIn()
    {
        Assert.True(_outcome!.SignedIn, $"Not signed in: {_outcome.Status} {_outcome.Location}");
    }

    private void ExpectRejected(string key = "Login_Invalid")
    {
        Assert.False(_outcome!.SignedIn, "The sign-in succeeded.");
        Assert.True(_outcome.Shows(SlotterDriver.TextIn("en", key)), $"The page does not show {key}.");
    }

    // --- Configuration ---

    [When(@"^`Ldap:Enabled` is false$")]
    public async Task Disabled()
    {
        _settings["Ldap:Enabled"] = "false";
        Directory("jdoe");
        await SignInAsync("jdoe", DirectoryPassword);
        Assert.False(_outcome!.SignedIn);
        await LocalAsync("ben");
        await SignInAsync("ben", LocalPassword);
    }

    [Then(@"^sign-in checks only local accounts$")]
    public async Task OnlyLocal()
    {
        Assert.False(_outcomes[0].SignedIn);
        Assert.Null(await AccountAsync("jdoe"));
        Assert.True(_outcomes[1].SignedIn);
    }

    [Given(@"^`Ldap:AttributeMapping:Attributes` maps ""([\w-]+)"" to ""(\w+)""$")]
    public void MapsAttribute(string key, string attribute)
    {
        _settings[$"Ldap:AttributeMapping:Attributes:{key}"] = attribute;
        _settings["Users:Attributes:0:Key"] = key;
        _settings["Users:Attributes:0:Label"] = "Student number";
    }

    [When(@"^""(\w+)"" signs in through LDAP$")]
    public async Task SignsInThroughLdap(string uid)
    {
        if (driver.HasServerStarted is false || !await DirectoryHasAsync(uid))
        {
            Directory(uid);
        }

        await SignInAsync(uid, DirectoryPassword);
    }

    private Task<bool> DirectoryHasAsync(string uid) =>
        Task.FromResult(driver.Server.Ldap.Find(new Slotter.Authentication.LdapOptions(), $"(uid={uid})", ["uid"]) is not null);

    [Then(@"^""([\w-]+)"" of ""(\w+)"" is the directory's ""(\w+)""$")]
    public async Task AttributeFromDirectory(string key, string userName, string attribute)
    {
        ExpectSignedIn();
        Assert.Equal("4711", await AttributeAsync(userName, key));
    }

    [Given(@"^`Ldap:Enabled`, `Ldap:UseSsl` and `Ldap:StartTls` are true$")]
    public void BothTls()
    {
        _settings["Ldap:UseSsl"] = "true";
        _settings["Ldap:StartTls"] = "true";
    }

    [When(@"^the application starts$")]
    public void AppStarts()
    {
        using var app = new SlotterWebFactory(_settings);
        _startup = Record.Exception(() => app.Services);
    }

    [Then(@"^the start fails with a message naming `([\w:]+)` and `([\w:]+)`$")]
    public void StartFails(string first, string second)
    {
        Assert.NotNull(_startup);
        Assert.Contains(first, _startup.ToString());
        Assert.Contains(second, _startup.ToString());
    }

    // --- Sign-in ---

    [Given(@"^the directory has ""(\w+)"" with mail ""([^""]+)""$")]
    public void DirectoryHas(string uid, string mail) => Directory(uid, mail);

    [When(@"^""(\w+)"" signs in with the directory password$")]
    public Task WithDirectoryPassword(string uid) => SignInAsync(uid, DirectoryPassword);

    [Then(@"^""(\w+)"" is signed in$")]
    public async Task IsSignedIn(string userName)
    {
        ExpectSignedIn();
        Assert.NotNull(await AccountAsync(userName));
    }

    /// <summary>The scenario continues the requirement's example: the directory has "jdoe" with mail "jdoe@example.org".</summary>
    [When(@"^the user enters ""([^""]+)"" and the directory password$")]
    public Task EntersEmail(string mail)
    {
        Directory("jdoe", mail);
        return SignInAsync(mail, DirectoryPassword);
    }

    [Given(@"^`Ldap:RequiredGroup` is set and ""(\w+)"" is not a member$")]
    public void RequiredGroup(string uid)
    {
        _settings["Ldap:RequiredGroup"] = "cn=lab,dc=example,dc=org";
        Directory(uid, group: "cn=other,dc=example,dc=org");
    }

    [When(@"^""(\w+)"" signs in with the correct password$")]
    public Task CorrectPassword(string uid) => SignInAsync(uid, DirectoryPassword);

    [Then(@"^the sign-in is rejected with the invalid sign-in message$")]
    public async Task RejectedInvalid()
    {
        ExpectRejected();
        Assert.Null(await AccountAsync("jdoe"));
    }

    [Given(@"^a local account ""(\w+)"" that is not in the directory and the fallback is on$")]
    public async Task LocalNotInDirectory(string userName)
    {
        _settings["Ldap:FallbackToLocalWhenUserNotFound"] = "true";
        Directory("jdoe");
        await LocalAsync(userName);
    }

    [When(@"^""(\w+)"" signs in with the local password$")]
    public Task WithLocalPassword(string userName) => SignInAsync(userName, LocalPassword);

    [Given(@"^the directory cannot be reached$")]
    public async Task DirectoryDown()
    {
        Directory("jdoe");
        driver.Server.Ldap.Down = true;
        await LocalAsync("jdoe");
    }

    [When(@"^""(\w+)"" signs in$")]
    public async Task SignsIn(string uid)
    {
        if (driver.Server.Ldap.Down)
        {
            await SignInAsync(uid, DirectoryPassword);
            await SignInAsync(uid, LocalPassword);
            return;
        }

        await SignInAsync(uid, DirectoryPassword);
    }

    [Then(@"^only a local account ""(\w+)"" with that password can sign in$")]
    public void OnlyLocalAccount(string userName)
    {
        Assert.False(_outcomes[0].SignedIn, "The directory password worked while the directory was down.");
        Assert.True(_outcomes[1].SignedIn);
    }

    // --- Accounts ---

    [When(@"^""(\w+)"" signs in through LDAP for the first time$")]
    public async Task FirstTime(string uid)
    {
        Directory(uid);
        Assert.Null(await AccountAsync(uid));
        await SignInAsync(uid, DirectoryPassword);
    }

    private const string ConfirmPage = "/account/confirm-legal-documents";

    /// <summary>Signs in for the first time, is sent to the confirmation page and submits it with the checkbox ticked or not.</summary>
    [When(@"^""(\w+)"" signs in through LDAP for the first time (and accepts the terms of use|and submits the page without accepting the terms of use)$")]
    public async Task FirstTimeWithTerms(string uid, string action)
    {
        await FirstTime(uid);
        Assert.False(_outcome!.SignedIn, "Signed in before the confirmation.");
        Assert.Equal(ConfirmPage, new Uri(new Uri(driver.Server.BaseUrl), _outcome.Location).AbsolutePath);
        _outcome = await _account.PostAsync(ConfirmPage, "confirm-legal-documents",
            action.StartsWith("and accepts", StringComparison.Ordinal) ? new() { ["Input.AcceptTerms"] = "true" } : []);
    }

    [Then(@"^an LDAP account ""(\w+)"" exists with the time of acceptance and ""\1"" is signed in$")]
    public async Task LdapAccountWithAcceptance(string uid)
    {
        ExpectSignedIn();
        var account = (await AccountAsync(uid))!;
        Assert.Equal(LoginMethod.Ldap, account.LoginMethod);
        Assert.Equal(driver.Server.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime, account.TermsAcceptedAt);
    }

    [Then(@"^no account ""(\w+)"" exists and the checkbox shows an error$")]
    public async Task NoAccountCheckboxError(string uid)
    {
        Assert.False(_outcome!.SignedIn, "The sign-in succeeded.");
        Assert.True(_outcome.Shows(SlotterDriver.TextIn("en", "Legal_AcceptTerms_Required")), "The page shows no checkbox error.");
        Assert.Null(await AccountAsync(uid));
    }

    /// <summary>An LDAP account that exists already: created at an earlier sign-in that accepted the configured terms of use.</summary>
    [Given(@"^the LDAP account ""(\w+)""$")]
    public async Task ExistingLdapAccount(string uid)
    {
        Directory(uid);
        await driver.AdministratorAsync();
        using var earlier = new AccountClient(driver);
        var outcome = await earlier.SignInAsync(uid, DirectoryPassword);
        if (!outcome.SignedIn)
        {
            outcome = await earlier.PostAsync(ConfirmPage, "confirm-legal-documents", new() { ["Input.AcceptTerms"] = "true" });
        }

        Assert.True(outcome.SignedIn, "The earlier sign-in failed.");
    }

    [Then(@"^""(\w+)"" is signed in without the confirmation page$")]
    public void SignedInWithoutConfirmation(string uid)
    {
        ExpectSignedIn();
        Assert.DoesNotContain(ConfirmPage, _outcome!.Location ?? "", StringComparison.Ordinal);
    }

    [Then(@"^an LDAP account ""(\w+)"" with the directory's name and email exists$")]
    public async Task LdapAccountExists(string uid)
    {
        ExpectSignedIn();
        var account = (await AccountAsync(uid))!;
        Assert.Equal((LoginMethod.Ldap, "Jane", "Doe", $"{uid}@example.org"), (account.LoginMethod, account.FirstName, account.LastName, account.Email));
    }

    [Given(@"^the LDAP account ""(\w+)"" has last name ""(\w+)"" and the directory now has ""(\w+)""$")]
    public async Task NameChanged(string uid, string before, string after)
    {
        Directory(uid, lastName: before);
        Assert.True((await SignInAsync(uid, DirectoryPassword)).SignedIn);
        driver.Server.Ldap.Set(uid, "sn", after);
    }

    [Then(@"^the account has last name ""(\w+)""$")]
    public async Task HasLastName(string lastName)
    {
        ExpectSignedIn();
        Assert.Equal(lastName, (await AccountAsync("jdoe"))!.LastName);
    }

    [Given(@"^a local account ""(\w+)""$")]
    public async Task LocalAccount(string userName)
    {
        Directory(userName);
        await LocalAsync(userName);
    }

    [When(@"^directory user ""(\w+)"" signs in through LDAP$")]
    public Task DirectoryUserSignsIn(string uid) => SignInAsync(uid, DirectoryPassword);

    [Then(@"^the sign-in is rejected and the local account is unchanged$")]
    public async Task LocalUnchanged()
    {
        ExpectRejected();
        var account = (await AccountAsync("jdoe"))!;
        Assert.Equal((LoginMethod.Password, "jdoe@example.org", (string?)null), (account.LoginMethod, account.Email, account.FirstName));
    }

    [Given(@"^the LDAP account ""(\w+)"" has email ""([^""]+)"" and the account ""(\w+)"" has email ""([^""]+)""$")]
    public async Task TwoEmails(string uid, string mail, string other, string otherMail)
    {
        Directory(uid, mail);
        Assert.True((await SignInAsync(uid, DirectoryPassword)).SignedIn);
        await LocalAsync(other);
        Assert.Equal(otherMail, (await AccountAsync(other))!.Email);
    }

    [When(@"^the directory email of ""(\w+)"" changes to ""([^""]+)"" and ""\1"" signs in$")]
    public async Task DirectoryEmailChanges(string uid, string mail)
    {
        Directory(uid, mail);
        await SignInAsync(uid, DirectoryPassword);
    }

    [Then(@"^the sign-in succeeds and ""(\w+)"" keeps ""([^""]+)""$")]
    public async Task KeepsEmail(string uid, string mail)
    {
        ExpectSignedIn();
        Assert.Equal(mail, (await AccountAsync(uid))!.Email);
    }

    [Given(@"^the directory entry of ""(\w+)"" has no `mail`$")]
    public void NoMail(string uid) => Directory(uid, mail: null);

    [Then(@"^the sign-in succeeds and the account has no email$")]
    public async Task NoEmail()
    {
        ExpectSignedIn();
        Assert.Null((await AccountAsync("jdoe"))!.Email);
    }

    [Given(@"^the LDAP account ""(\w+)"" is deactivated$")]
    public async Task Deactivated(string uid)
    {
        Directory(uid);
        using (var first = new AccountClient(driver))
        {
            await driver.AdministratorAsync();
            Assert.True((await first.SignInAsync(uid, DirectoryPassword)).SignedIn);
        }

        await driver.AddExistingUserAsync(uid);
        await driver.UpdateUserAsync(uid, u => u.IsDeactivated = true);
    }

    [When(@"^""(\w+)"" signs in with the correct directory password$")]
    public Task CorrectDirectoryPassword(string uid) => SignInAsync(uid, DirectoryPassword);

    [Then(@"^the sign-in is rejected with the message that the account is deactivated$")]
    public void RejectedDeactivated() => ExpectRejected("Login_Deactivated");
}
