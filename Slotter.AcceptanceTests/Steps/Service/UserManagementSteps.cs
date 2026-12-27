using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authentication;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Email;
using Slotter.Events;
using Slotter.Users;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Account management through <see cref="UserAdminService"/>. "an administrator" is the account that arranges the data. Sign-in and
/// pages opened from emails act through the browser.
/// </summary>
[Binding]
[Scope(Feature = "user-management")]
public sealed class UserManagementSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string NewPassword = "Other-456";
    private readonly List<UserResult> _results = [];
    private string? _ben;

    // --- Helpers ---

    private async Task<UserResult> UsersAsync(Func<UserAdminService, Task<UserResult>> action)
    {
        var result = await driver.WithAsync(action);
        _results.Add(result);
        return result;
    }

    private UserResult Last => _results[^1];

    private static UserInput Input(string userName, string? email = null) =>
        new() { UserName = userName, Email = email ?? $"{userName}@example.com" };

    private async Task<UserResult> CreateAsync(ClaimsPrincipal actor, UserInput input, string? password)
    {
        var result = await UsersAsync(s => s.CreateAsync(actor, input, password));
        if (result.Succeeded && input.UserName == "ben")
        {
            _ben = result.Id;
        }

        return result;
    }

    /// <summary>Account "ben" with email ben@example.com and password <see cref="SlotterDriver.Password"/>.</summary>
    private async Task<string> BenAsync()
    {
        if (_ben is null)
        {
            var result = await driver.WithAsync<UserAdminService, UserResult>(async s =>
                await s.CreateAsync(await driver.AdministratorAsync(), Input("ben"), SlotterDriver.Password));
            Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(i => i.Code)));
            _ben = result.Id;
        }

        return _ben!;
    }

    private async Task<ApplicationUser?> FindAsync(string userName)
    {
        await using var db = await driver.DbAsync();
        return await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.UserName == userName);
    }

    private async Task<bool> CanSignInAsync(string userName, string password)
    {
        using var scope = driver.Server.Services.CreateScope();
        var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        var user = await signIn.UserManager.FindByNameAsync(userName);
        return user is not null && (await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: false)).Succeeded;
    }

    private async Task<ClaimsPrincipal> UserWithAsync(string userName, params string[] permissions)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, permissions, act: false);
        }

        return driver.Principal(userName);
    }

    private async Task<string> AdministratorIdAsync() => (await driver.AdministratorAsync()).FindFirstValue(ClaimTypes.NameIdentifier)!;

    private void ExpectRejected(string? code = null, string? field = null)
    {
        Assert.NotEmpty(_results);
        Assert.All(_results, r =>
        {
            Assert.False(r.Succeeded, "The operation succeeded.");
            if (code is not null)
            {
                Assert.Contains(r.Issues, i => i.Code == code && (field is null || i.Field == field));
            }
        });
    }

    private static string Link(EmailMessage mail) => mail.Link();

    // --- Permission ---

    [Given(@"^a user without ""Manage users""$")]
    public async Task WithoutManageUsers()
    {
        await UserWithAsync("hiwi", [.. Permissions.All.Where(p => p != Permissions.ManageUsers)]);
        await BenAsync();
    }

    [When(@"^the user calls any user management operation$")]
    public async Task CallsAny()
    {
        var actor = driver.Principal("hiwi");
        var ben = await BenAsync();
        var page = await driver.WithAsync<UserAdminService, UserPage>(s => s.ListAsync(actor, null, UserStatusFilter.All, 0));
        Assert.Empty(page.Items);
        Assert.Null(await driver.WithAsync<UserAdminService, UserDetails?>(s => s.GetAsync(actor, ben)));
        await UsersAsync(s => s.CreateAsync(actor, Input("carl"), SlotterDriver.Password));
        await UsersAsync(s => s.UpdateAsync(actor, ben, new UserInput { UserName = "ben", Email = "ben@example.com", LastName = "Changed" }));
        await UsersAsync(s => s.SetPasswordAsync(actor, ben, NewPassword));
        await UsersAsync(s => s.SendSetPasswordEmailAsync(actor, ben));
        await UsersAsync(s => s.SetDeactivatedAsync(actor, ben, true));
        await UsersAsync(s => s.DeleteAsync(actor, ben, true));
    }

    [Then(@"^the operation is rejected and nothing changes$")]
    public async Task RejectedNothingChanges()
    {
        ExpectRejected(UserIssueCodes.NotPermitted);
        Assert.Null(await FindAsync("carl"));
        var ben = (await FindAsync("ben"))!;
        Assert.Equal((null, false), (ben.LastName, ben.IsDeactivated));
        Assert.True(await CanSignInAsync("ben", SlotterDriver.Password));
        Assert.Empty(driver.Server.Emails.Sent);
    }

    // --- Create ---

    [When(@"^an administrator creates ""(\w+)"" with email ""([^""]+)"" and a valid password$")]
    public async Task CreatesWithEmail(string userName, string email) =>
        await CreateAsync(await driver.AdministratorAsync(), Input(userName, email), SlotterDriver.Password);

    [Then(@"^account ""(\w+)"" exists, its email is confirmed and ""\w+"" can sign in with that password$")]
    public async Task ExistsConfirmed(string userName)
    {
        Assert.True(Last.Succeeded, string.Join(", ", Last.Issues.Select(i => i.Code)));
        Assert.True((await FindAsync(userName))!.EmailConfirmed);
        Assert.True(await CanSignInAsync(userName, SlotterDriver.Password));
    }

    /// <summary>A local account created outside user management, e.g. before local sign-in was turned off.</summary>
    [Given(@"^the local account ""ben"" with email ""ben@example.org""$")]
    public async Task LocalBen() => _ben = (await driver.CreateUserAsync("ben", [], act: false)).Id;

    [Then(@"^no account ""(\w+)"" exists$")]
    public async Task NoAccount(string userName)
    {
        Assert.False(Last.Succeeded);
        Assert.Null(await FindAsync(userName));
    }

    [Given(@"^an account with email ""([^""]+)""$")]
    public async Task AccountWithEmail(string email) => await BenAsync();

    [When(@"^an administrator creates ""(\w+)"" with email ""([^""]+)""$")]
    public async Task CreatesWithEmailOnly(string userName, string email) =>
        await CreateAsync(await driver.AdministratorAsync(), Input(userName, email), SlotterDriver.Password);

    [Then(@"^creation is rejected with an error for the email and no account is created$")]
    public async Task EmailRejected()
    {
        Assert.Contains(Last.Issues, i => i.Code == UserIssueCodes.EmailInUse && i.Field == UserFields.Email);
        Assert.Null(await FindAsync("ben2"));
    }

    [When(@"^an administrator creates ""(\w+)"" with password ""([^""]+)""$")]
    public async Task CreatesWithPassword(string userName, string password) =>
        await CreateAsync(await driver.AdministratorAsync(), Input(userName), password);

    [Then(@"^creation is rejected with the password rule errors$")]
    public async Task PasswordRules()
    {
        Assert.False(Last.Succeeded);
        Assert.True(Last.Issues.Count >= 2, string.Join(", ", Last.Issues.Select(i => i.Code)));
        Assert.All(Last.Issues, i => Assert.Equal(UserFields.Password, i.Field));
        Assert.Null(await FindAsync("ben"));
    }

    [When(@"^an administrator creates ""(\w+)"" with invitation$")]
    public async Task CreatesWithInvitation(string userName) => await CreateAsync(await driver.AdministratorAsync(), Input(userName), null);

    [Then(@"^""(\w+)"" has no password$")]
    public async Task NoPassword(string userName)
    {
        Assert.True(Last.Succeeded);
        Assert.Null((await FindAsync(userName))!.PasswordHash);
    }

    [Then(@"^""([^""]+)"" receives an invitation with a link to `([^`]+)`$")]
    public void ReceivesInvitation(string email, string path)
    {
        var mail = Assert.Single(driver.Server.Emails.Sent);
        Assert.Equal((email, EmailTypes.Invitation), (mail.To.Address, mail.Type));
        Assert.Equal(path, new Uri(Link(mail)).AbsolutePath);
        Assert.DoesNotContain(SlotterDriver.Password, mail.TextBody);
    }

    [When(@"^an administrator creates ""(\w+)"" with a password$")]
    public async Task CreatesWithAPassword(string userName) =>
        await CreateAsync(await driver.AdministratorAsync(), Input(userName), SlotterDriver.Password);

    [Then(@"^no email is sent$")]
    public void NoEmail()
    {
        Assert.True(Last.Succeeded);
        Assert.Empty(driver.Server.Emails.Sent);
    }

    [Given(@"^""(\w+)"" was created with invitation$")]
    public Task CreatedWithInvitation(string userName) => CreatesWithInvitation(userName);

    /// <summary>Opens the set-password link of the email and fills a valid password; the caller submits.</summary>
    private async Task<IPage> FillInvitationAsync(string userName)
    {
        var link = new Uri(Link(Assert.Single(driver.Server.Emails.Sent)));
        var page = await driver.GotoAsync(link.PathAndQuery);
        await page.Locator("input[name='Input.Email']").FillAsync($"{userName}@example.com");
        await page.Locator("input[name='Input.Password']").FillAsync(NewPassword);
        await page.Locator("input[name='Input.ConfirmPassword']").FillAsync(NewPassword);
        return page;
    }

    private static async Task SubmitInvitationAsync(IPage page)
    {
        await page.Locator("form button[type='submit']").ClickAsync();
        await Expect(page).Not.ToHaveURLAsync(new Regex("/account/reset-password(\\?|$)"));
    }

    [When(@"^""(\w+)"" opens the invitation link and enters a valid password$")]
    public async Task OpensInvitation(string userName) => await SubmitInvitationAsync(await FillInvitationAsync(userName));

    [When(@"^""(\w+)"" opens the invitation link, enters a valid password and accepts the terms of use$")]
    public async Task OpensInvitationAndAccepts(string userName)
    {
        var page = await FillInvitationAsync(userName);
        await page.GetByTestId("accept-terms").CheckAsync();
        await SubmitInvitationAsync(page);
    }

    [When(@"^""(\w+)"" opens the invitation link and enters a valid password without accepting the terms of use$")]
    public async Task OpensInvitationWithoutAccepting(string userName)
    {
        var page = await FillInvitationAsync(userName);
        await page.Locator("form button[type='submit']").ClickAsync();
        await Expect(page.GetByText(SlotterDriver.TextIn("en", "Legal_AcceptTerms_Required"))).ToBeVisibleAsync();
    }

    [Then(@"^""(\w+)"" has no password and the checkbox shows an error$")]
    public async Task NoPasswordCheckboxError(string userName)
    {
        Assert.Null((await FindAsync(userName))!.PasswordHash);
        await Expect((await driver.PageAsync()).GetByText(SlotterDriver.TextIn("en", "Legal_AcceptTerms_Required"))).ToBeVisibleAsync();
    }

    [Then(@"^""(\w+)"" can sign in with that password and the time of acceptance is stored$")]
    public async Task CanSignInAndAccepted(string userName)
    {
        Assert.True(await CanSignInAsync(userName, NewPassword));
        Assert.Equal(driver.Server.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime, (await FindAsync(userName))!.TermsAcceptedAt);
    }

    [Then(@"^the set-password page shows no terms of use checkbox$")]
    public async Task NoCheckboxOnSetPassword()
    {
        Assert.True(Last.Succeeded);
        var page = await driver.GotoAsync(new Uri(Link(Assert.Single(driver.Server.Emails.Sent))).PathAndQuery);
        await Expect(page.Locator("input[name='Input.Password']")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("accept-terms")).ToHaveCountAsync(0);
    }

    [Then(@"^""(\w+)"" can sign in with that password$")]
    public async Task CanSignInWithNew(string userName) => Assert.True(await CanSignInAsync(userName, NewPassword));

    [Given(@"^the SMTP server is unreachable$")]
    public void SmtpUnreachable() => driver.Server.Emails.Succeed = false;

    [Then(@"^account ""(\w+)"" exists and the result states that the invitation was not sent$")]
    public async Task NotSent(string userName)
    {
        Assert.True(Last.Succeeded);
        Assert.False(Last.EmailSent);
        Assert.NotNull(await FindAsync(userName));
    }

    // --- Change ---

    private async Task<UserResult> ChangeAsync(ClaimsPrincipal actor, string id, Action<UserInput> change)
    {
        var details = await driver.WithAsync<UserAdminService, UserDetails?>(async s => await s.GetAsync(await driver.AdministratorAsync(), id));
        var input = details!.Input.Clone();
        change(input);
        return await UsersAsync(s => s.UpdateAsync(actor, id, input));
    }

    [When(@"^an administrator changes the last name of ""(\w+)"" to ""(\w+)""$")]
    public async Task ChangesLastName(string userName, string lastName) =>
        await ChangeAsync(await driver.AdministratorAsync(), await BenAsync(), i => i.LastName = lastName);

    [Then(@"^the account has last name ""(\w+)"" and an ""account changed"" event lists the last name$")]
    public async Task LastNameChanged(string lastName)
    {
        Assert.True(Last.Succeeded);
        Assert.Equal(lastName, (await FindAsync("ben"))!.LastName);
        Assert.Contains(await service.EventLogAsync(), e => e.Contains("changed") && e.Contains(nameof(UserInput.LastName)) && e.EndsWith("| ben"));
    }

    [Given(@"^""(\w+)"" has login method LDAP$")]
    public async Task LdapAccount(string userName)
    {
        await driver.AdministratorAsync();
        using var scope = driver.Server.Services.CreateScope();
        var sync = ActivatorUtilities.CreateInstance<LdapUserSync>(scope.ServiceProvider);
        Assert.NotNull(await sync.CreateOrUpdateAsync(new LdapUserInfo(userName, "John", "Doe", $"{userName}@example.org", new Dictionary<string, string?>())));
    }

    [When(@"^an authorized user tries to change the email of ""(\w+)""$")]
    public async Task ChangesLdapEmail(string userName) =>
        await ChangeAsync(await driver.AdministratorAsync(), (await FindAsync(userName))!.Id, i => i.Email = "other@example.org");

    [Then(@"^the change is rejected$")]
    public async Task ChangeRejected()
    {
        ExpectRejected(UserIssueCodes.ExternalProfile);
        Assert.Equal("jdoe@example.org", (await FindAsync("jdoe"))!.Email);
    }

    // --- Passwords ---

    [When(@"^an administrator sends a set-password email to ""(\w+)""$")]
    public async Task SendsSetPassword(string userName)
    {
        var id = await BenAsync();
        await UsersAsync(async s => await s.SendSetPasswordEmailAsync(await driver.AdministratorAsync(), id));
    }

    [Then(@"^""([^""]+)"" receives the invitation with a set-password link and ""(\w+)"" can still sign in with the old password$")]
    public async Task ReceivesSetPassword(string email, string userName)
    {
        Assert.True(Last.Succeeded);
        ReceivesInvitation(email, "/account/reset-password");
        Assert.True(await CanSignInAsync(userName, SlotterDriver.Password));
    }

    [When(@"^an administrator sets a new valid password for ""(\w+)""$")]
    public async Task SetsPassword(string userName)
    {
        var id = await BenAsync();
        await UsersAsync(async s => await s.SetPasswordAsync(await driver.AdministratorAsync(), id, NewPassword));
    }

    [Then(@"^the old password no longer works and the new one does$")]
    public async Task PasswordReplaced()
    {
        Assert.True(Last.Succeeded);
        Assert.False(await CanSignInAsync("ben", SlotterDriver.Password));
        Assert.True(await CanSignInAsync("ben", NewPassword));
        Assert.Empty(driver.Server.Emails.Sent);
    }

    // --- Scope ---

    [When(@"^a user with ""Manage users"" changes the own last name$")]
    public async Task ChangesOwnLastName()
    {
        var actor = await UserWithAsync("hiwi", Permissions.ManageUsers);
        await ChangeAsync(actor, driver.User("hiwi").Id, i => i.LastName = "Miller");
    }

    [Then(@"^the change is saved$")]
    public async Task ChangeSaved()
    {
        Assert.True(Last.Succeeded, string.Join(", ", Last.Issues.Select(i => i.Code)));
        Assert.Equal("Miller", (await FindAsync("hiwi"))!.LastName);
    }

    [When(@"^an administrator tries to delete the own account$")]
    public async Task DeletesOwn() => await UsersAsync(async s => await s.DeleteAsync(await driver.AdministratorAsync(), await AdministratorIdAsync(), true));

    [Then(@"^the deletion is rejected$")]
    public async Task DeletionRejected()
    {
        ExpectRejected(UserIssueCodes.OwnAccount);
        Assert.NotNull(await FindAsync(SlotterDriver.AdminName));
    }

    // --- Target's permissions ---

    [Given(@"^""(\w+)"" holds ""Manage users"" but not `Administrator`$")]
    public async Task HiwiNotAdministrator(string userName) => await UserWithAsync(userName, Permissions.ManageUsers);

    [When(@"^""(\w+)"" tries to set the password of an administrator$")]
    public async Task TriesSetPassword(string userName) =>
        await UsersAsync(async s => await s.SetPasswordAsync(driver.Principal(userName), await AdministratorIdAsync(), NewPassword));

    [Then(@"^the action is rejected$")]
    public void ActionRejected() => ExpectRejected(UserIssueCodes.MissingPermissions);

    [Then(@"^""(\w+)"" can still change the administrator's last name$")]
    public async Task CanChangeLastName(string userName)
    {
        _results.Clear();
        await ChangeAsync(driver.Principal(userName), await AdministratorIdAsync(), i => i.LastName = "Miller");
        Assert.True(Last.Succeeded, string.Join(", ", Last.Issues.Select(i => i.Code)));
    }

    [When(@"^""(\w+)"" changes the email of an administrator$")]
    public async Task ChangesAdministratorEmail(string userName) =>
        await ChangeAsync(driver.Principal(userName), await AdministratorIdAsync(), i => i.Email = "hiwi-owned@example.org");

    [Then(@"^the change is rejected and the email stays unchanged$")]
    public async Task EmailUnchanged()
    {
        ExpectRejected(UserIssueCodes.MissingPermissions);
        Assert.Equal($"{SlotterDriver.AdminName}@example.org", (await FindAsync(SlotterDriver.AdminName))!.Email);
    }

    [Given(@"^""(\w+)"" holds every permission through a custom role but is not a member of `Administrator`$")]
    public async Task EveryPermission(string userName) => await UserWithAsync(userName, [.. Permissions.All]);

    [When(@"^""(\w+)"" sets the password of an administrator$")]
    public Task SetsAdministratorPassword(string userName) => TriesSetPassword(userName);

    // --- Roles on accounts ---

    [Given(@"^an administrator$")]
    public async Task AnAdministrator() => await driver.AdministratorAsync();

    [When(@"^the administrator creates ""(\w+)"" with role ""([^""]+)""$")]
    public async Task CreatesWithRole(string userName, string role)
    {
        var roleId = await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours]);
        var input = Input(userName);
        input.RoleIds = [roleId];
        await CreateAsync(await driver.AdministratorAsync(), input, SlotterDriver.Password);
    }

    [Then(@"^""(\w+)"" holds ""([^""]+)"" and a ""member added"" event is recorded$")]
    public async Task HoldsRole(string userName, string role)
    {
        Assert.True(Last.Succeeded, string.Join(", ", Last.Issues.Select(i => i.Code)));
        await using var db = await driver.DbAsync();
        var id = (await FindAsync(userName))!.Id;
        var roleId = driver.RoleId(role);
        Assert.True(await db.UserRoles.AnyAsync(ur => ur.UserId == id && ur.RoleId == roleId));
        Assert.Contains(await service.EventLogAsync(), e => e.Contains(userName) && e.Contains(role) && e.Contains("added"));
    }

    [Given(@"^""(\w+)"" holds ""Manage users"" but not ""Manage role members""$")]
    public async Task HiwiWithoutRoles(string userName) => await UserWithAsync(userName, Permissions.ManageUsers, Permissions.ManageOpeningHours);

    [When(@"^the administrator creates ""(\w+)"" with role `Signed-in users`$")]
    public async Task CreatesWithSignedInUsers(string userName)
    {
        _assignedRole = BuiltInRoles.SignedInUsersId;
        var input = Input(userName);
        input.RoleIds = [BuiltInRoles.SignedInUsersId];
        await CreateAsync(await driver.AdministratorAsync(), input, SlotterDriver.Password);
    }

    private string? _assignedRole;

    [When(@"^""(\w+)"" creates an account with role ""([^""]+)""$")]
    public async Task HiwiCreatesWithRole(string userName, string role)
    {
        var roleId = await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours]);
        var input = Input("ben");
        input.RoleIds = [roleId];
        await CreateAsync(driver.Principal(userName), input, SlotterDriver.Password);
    }

    [Then(@"^the role assignment is rejected$")]
    public async Task RoleAssignmentRejected()
    {
        ExpectRejected(_assignedRole is null ? UserIssueCodes.RolesNotPermitted : UserIssueCodes.ImplicitRole);
        await using var db = await driver.DbAsync();
        var roleId = _assignedRole ?? driver.RoleId("Student assistant");
        Assert.False(await db.UserRoles.AnyAsync(ur => ur.RoleId == roleId));
    }

    // --- Deactivate (sign-in through the browser) ---

    private async Task DeactivateAsync(string userName, bool deactivated)
    {
        var id = await BenAsync();
        var result = await UsersAsync(async s => await s.SetDeactivatedAsync(await driver.AdministratorAsync(), id, deactivated));
        Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(i => i.Code)));
    }

    [Given(@"^""(\w+)"" is deactivated$")]
    public Task IsDeactivated(string userName) => DeactivateAsync(userName, true);

    private async Task<IPage> LoginAsync(string userName, string password)
    {
        var page = await driver.PageAsync();
        await page.Context.ClearCookiesAsync();
        await driver.GotoAsync("/account/login");
        var form = page.Locator("form").Filter(new() { Has = page.Locator("input[name='Input.UserName']") });
        await form.Locator("input[name='Input.UserName']").FillAsync(userName);
        await form.Locator("input[name='Input.Password']").FillAsync(password);
        await form.Locator("button[type='submit']").ClickAsync();
        return page;
    }

    [When(@"^""(\w+)"" signs in with the correct password$")]
    public async Task SignsInCorrect(string userName) => await LoginAsync(userName, SlotterDriver.Password);

    [When(@"^someone signs in as ""(\w+)"" with a wrong password$")]
    public async Task SignsInWrong(string userName) => await LoginAsync(userName, "Wrong-789");

    private async Task SignInFailsAsync(string key)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/account/login"));
        await Expect(page.GetByText(driver.Text(key))).ToBeVisibleAsync();
    }

    [Then(@"^sign-in fails with the message that the account is deactivated$")]
    public Task FailsDeactivated() => SignInFailsAsync("Login_Deactivated");

    [Then(@"^sign-in fails with the generic invalid sign-in message$")]
    public Task FailsInvalid() => SignInFailsAsync("Login_Invalid");

    [Given(@"^""(\w+)"" is signed in$")]
    public async Task IsSignedIn(string userName)
    {
        await BenAsync();
        var page = await LoginAsync(userName, SlotterDriver.Password);
        await Expect(page).Not.ToHaveURLAsync(new Regex("/account/login"));
    }

    [When(@"^an administrator deactivates ""(\w+)""$")]
    public Task Deactivates(string userName) => DeactivateAsync(userName, true);

    [Then(@"^within one minute ""(\w+)"" is signed out and sees the sign-in page$")]
    public async Task SignedOut(string userName)
    {
        var time = driver.Server.Services.GetRequiredService<TimeProvider>();
        driver.Server.SetLocal(TimeZoneInfo.ConvertTime(time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(SlotterServer.TimeZone)).DateTime.AddMinutes(1).AddSeconds(1));
        var page = await driver.PageAsync();
        await page.GotoAsync("/bookings");
        await Expect(page).ToHaveURLAsync(new Regex("/account/login"));
    }

    [When(@"^an administrator reactivates ""(\w+)""$")]
    public async Task Reactivates(string userName)
    {
        await DeactivateAsync(userName, true);
        await DeactivateAsync(userName, false);
    }

    [Then(@"^""(\w+)"" can sign in again$")]
    public async Task CanSignInAgain(string userName)
    {
        var page = await LoginAsync(userName, SlotterDriver.Password);
        await Expect(page).Not.ToHaveURLAsync(new Regex("/account/login"));
    }

    // --- Delete ---

    private int? _booking;
    private int? _event;

    /// <summary>A booking of "ben" last week and his registration for an event of last week.</summary>
    private async Task PastDataAsync(bool registration)
    {
        await BenAsync();
        await driver.AddExistingUserAsync("ben");
        await driver.CreateResourceAsync("Laser cutter");
        _booking = await driver.BookAsync("ben", "Laser cutter", driver.Day(-7, 13), driver.Day(-7, 14), bookedBy: SlotterDriver.AdminName);
        if (registration)
        {
            _event = await driver.CreateEventAsync(new EventInput("Laser cutter introduction", null, driver.Day(-6, 13), driver.Day(-6, 14), null, null,
                await driver.AdminIdAsync(), [], new EventRegistrationInput(true)));
            await driver.Server.AtAsync(driver.Day(-7, 9), () => driver.RegisterAsync("ben", _event.Value));
        }
    }

    [When(@"^an administrator deletes ""(\w+)"" and chooses to keep owned data$")]
    public async Task DeletesKeep(string userName)
    {
        await PastDataAsync(registration: true);
        var id = await BenAsync();
        await UsersAsync(async s => await s.DeleteAsync(await driver.AdministratorAsync(), id, false));
    }

    [Then(@"^account ""(\w+)"" no longer exists and his past bookings and registrations remain anonymized$")]
    public async Task GoneAnonymized(string userName)
    {
        Assert.True(Last.Succeeded, string.Join(", ", Last.Issues.Select(i => i.Code)));
        Assert.Null(await FindAsync(userName));
        await using var db = await driver.DbAsync();
        Assert.Null((await db.Bookings.SingleAsync(b => b.Id == _booking)).UserId);
        Assert.Null((await db.EventRegistrations.SingleAsync(r => r.EventId == _event)).UserId);
    }

    [Given(@"^the data of ""(\w+)"" cannot be deleted because of an error$")]
    public async Task CannotDelete(string userName)
    {
        await BenAsync();
        driver.Server.FailDeletionOf = userName;
    }

    [When(@"^an administrator deletes ""(\w+)""$")]
    public async Task Deletes(string userName)
    {
        var id = await BenAsync();
        await UsersAsync(async s => await s.DeleteAsync(await driver.AdministratorAsync(), id, true));
    }

    [Then(@"^account ""(\w+)"" still exists and the error is reported$")]
    public async Task StillExists(string userName)
    {
        ExpectRejected(UserIssueCodes.DeletionFailed);
        Assert.NotNull(await FindAsync(userName));
    }

    [Then(@"^an event ""account created"" with the administrator as actor, ""(\w+)"" as subject and ""invitation sent"" is recorded$")]
    public async Task CreatedEvent(string userName)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == Slotter.EventLog.EventTypes.Authentication.AccountCreated && e.SubjectName == userName);
        Assert.Equal(SlotterDriver.AdminName, entry.ActorName);
        Assert.Equal(InvitationStates.Sent, entry.Details[Slotter.EventLog.EventDetailKeys.Invitation]);
    }

    [Given(@"^""(\w+)"" has a past booking$")]
    public Task PastBooking(string userName) => PastDataAsync(registration: false);

    [When(@"^""(\w+)"" deletes the own account under personal data$")]
    public async Task DeletesOwnAccount(string userName)
    {
        var id = await BenAsync();
        await UsersAsync(s => s.DeleteOwnAccountAsync(id));
    }

    [Then(@"^account ""(\w+)"" no longer exists and the booking shows ""deleted user""$")]
    public async Task BookingDeletedUser(string userName)
    {
        Assert.True(Last.Succeeded, string.Join(", ", Last.Issues.Select(i => i.Code)));
        Assert.Null(await FindAsync(userName));
        var details = await driver.WithAsync<Slotter.Bookings.BookingService, Slotter.Bookings.BookingDetails?>(async s =>
            await s.GetAsync(await driver.AdministratorAsync(), _booking!.Value));
        Assert.NotNull(details);
        Assert.Null(details.User);
    }

    // --- Activity ---

    private DateTime UtcNow => driver.Server.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;

    [When(@"^""(\w+)"" signs in$")]
    public async Task SignsIn(string userName)
    {
        await driver.CreateUserAsync(userName, []);
        driver.Server.SetLocal(driver.Day(0, 10, 30));
        await driver.SignInAsync(userName);
    }

    [Then(@"^the last activity of ""(\w+)"" is the sign-in time$")]
    public async Task ActivityIsSignIn(string userName) => Assert.Equal(UtcNow, (await FindAsync(userName))!.LastActivityAt);

    [Given(@"^""(\w+)"" last signed in 20 days ago and stays signed in through ""remember me""$")]
    public async Task RememberedSession(string userName)
    {
        await driver.CreateUserAsync(userName, []);
        driver.Server.SetLocal(driver.Day(-20, 10));
        var page = await driver.GotoAsync("/account/login");
        var form = page.Locator("form").Filter(new() { Has = page.Locator("input[name='Input.UserName']") });
        await form.Locator("input[name='Input.UserName']").FillAsync(userName);
        await form.Locator("input[name='Input.Password']").FillAsync(SlotterDriver.Password);
        await form.GetByText(driver.Text("Login_RememberMe")).ClickAsync();
        await Expect(form.Locator("input[name='Input.RememberMe']")).ToHaveValueAsync("True");
        await form.Locator("button[type='submit']").ClickAsync();
        await Expect(page).Not.ToHaveURLAsync(new Regex("/account/login"));
        Assert.Equal(driver.Day(-20, 10), TimeZoneInfo.ConvertTimeFromUtc((await FindAsync(userName))!.LastActivityAt!.Value,
            TimeZoneInfo.FindSystemTimeZoneById(SlotterServer.TimeZone)));

        // The sign-in cookie expires 14 days after its last use; a visit in between keeps the session.
        driver.Server.SetLocal(driver.Day(-10, 10));
        await driver.GotoAsync("/bookings");
        await Expect(page).ToHaveURLAsync(new Regex("/bookings$"));
    }

    [When(@"^""(\w+)"" opens a page today$")]
    public async Task OpensToday(string userName)
    {
        driver.Server.SetLocal(driver.Day(0, 9));
        var page = await driver.GotoAsync("/bookings");
        await Expect(page).ToHaveURLAsync(new Regex("/bookings$"));
    }

    [Then(@"^the last activity of ""(\w+)"" is today$")]
    public async Task ActivityToday(string userName)
    {
        var at = TimeZoneInfo.ConvertTimeFromUtc((await FindAsync(userName))!.LastActivityAt!.Value, TimeZoneInfo.FindSystemTimeZoneById(SlotterServer.TimeZone));
        Assert.Equal(driver.Day(0, 0).Date, at.Date);
    }

    [Given(@"^""(\w+)"" was last active (\d+) days ago$")]
    public async Task LastActiveDaysAgo(string userName, int days)
    {
        await driver.CreateUserAsync(userName, [], act: false);
        await driver.UpdateUserAsync(userName, u => u.LastActivityAt = UtcNow.AddDays(-days));
    }

    /// <summary>The view is started by posting the start form with the browser's cookies (view-as).</summary>
    [When(@"^an administrator views Slotter as ""(\w+)"" and opens `([^`]+)`$")]
    public async Task ViewsAsAndOpens(string userName, string path)
    {
        await driver.AdministratorAsync();
        await driver.ViewAsUserAsync(SlotterDriver.AdminName, userName);
        var page = await driver.GotoAsync(path);
        await Expect(page.GetByTestId("view-banner")).ToBeVisibleAsync();
    }

    [Then(@"^the last activity of ""(\w+)"" is (\d+) days ago$")]
    public async Task ActivityDaysAgo(string userName, int days) =>
        Assert.Equal(UtcNow.AddDays(-days), (await FindAsync(userName))!.LastActivityAt);
}
