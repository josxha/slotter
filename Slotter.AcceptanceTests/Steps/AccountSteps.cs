using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Data;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Users, permissions and sign-in. Users the specs name without arranging them hold "book resources".</summary>
[Binding]
public sealed class AccountSteps(SlotterDriver driver)
{
    /// <summary>Name of the account behind "a user" and "the user".</summary>
    public const string DefaultUser = "user";

    /// <summary>"book resources", "manage roles" and "manage users", "a", "b" and "c".</summary>
    private const string PermissionList = @"(""[^""]+""(?:(?:, | and )""[^""]+"")*)";

    [Given(@"^""(\w+)"" holds " + PermissionList + "$")]
    public Task UserHolds(string userName, string permissions) => UserHoldsButNot(userName, permissions, "");

    [Given(@"^""(\w+)"" holds " + PermissionList + " but not " + PermissionList + "$")]
    public Task UserHoldsButNot(string userName, string permissions, string notHeld)
    {
        var held = Permissions(permissions);
        if (held.Intersect(Permissions(notHeld)).Any())
        {
            throw new ArgumentException($"\"{userName}\" cannot hold and not hold the same permission.");
        }

        return driver.CreateUserAsync(userName, held);
    }

    [Given(@"^""(\w+)"" holds no permission$")]
    public Task UserHoldsNothing(string userName) => driver.CreateUserAsync(userName, []);

    [Given(@"^a user who holds " + PermissionList + "$")]
    [Given(@"^a user who holds only (""[^""]+"")$")]
    public Task AUserHolds(string permissions) => UserHolds(DefaultUser, permissions);

    [Given(@"^a user who holds " + PermissionList + " but not " + PermissionList + "$")]
    public Task AUserHoldsButNot(string permissions, string notHeld) => UserHoldsButNot(DefaultUser, permissions, notHeld);

    /// <summary>Every other permission, so a page that checks the wrong permission shows up.</summary>
    [Given(@"^a user who holds every permission but not " + PermissionList + "$")]
    public Task AUserHoldsAllBut(string notHeld) =>
        driver.CreateUserAsync(DefaultUser, Slotter.Authorization.Permissions.All.Except(Permissions(notHeld)).ToList());

    [Given(@"^a user who holds no permission$")]
    public Task AUserHoldsNothing() => UserHoldsNothing(DefaultUser);

    /// <summary>Sets a configuration value before the app starts; <c>App:Currency</c> has its own step with demo data.</summary>
    [Given(@"^the setting `(?!App:Currency`|Accounts:AllowLocalSignIn`)([^`]+)` is `([^`]+)`$")]
    public void Setting(string key, string value) => driver.Configure(key, value);

    /// <summary>
    /// Turns off local sign-in. Slotter needs another sign-in method then, so LDAP is enabled against the fake directory, which knows no
    /// account unless a step adds one. A step that wants another method overrides <c>Ldap:Enabled</c>.
    /// </summary>
    [Given(@"^the setting `Accounts:AllowLocalSignIn` is `false`$")]
    public void LocalSignInOff()
    {
        driver.Configure("Accounts:AllowLocalSignIn", "false");
        driver.Configure("Ldap:Enabled", "true");
        driver.Configure("Ldap:Host", "ldap.example.org");
        driver.Configure("Ldap:BaseDn", "dc=example,dc=org");
    }

    /// <summary>Applies to the browser opened by the next step.</summary>
    [Given(@"^the UI language is German$")]
    public void UiLanguageGerman() => driver.Locale = "de-DE";

    [Given(@"^an anonymous visitor who opened the booking calendar and was redirected to sign-in$")]
    public async Task VisitorRedirectedFromCalendar()
    {
        var page = await driver.GotoAsync("/calendar");
        await Expect(page).ToHaveURLAsync(new Regex("/account/login"));
    }

    /// <summary>Continues on the sign-in page the visitor was redirected to, so the return URL is kept.</summary>
    [When(@"^the visitor signs in$")]
    public async Task VisitorSignsIn()
    {
        await driver.EnsureUserAsync("visitor");
        await driver.SubmitLoginAsync("visitor");
    }

    [Then(@"^the sign-in page is shown$")]
    public async Task SignInPageShown()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/account/login"));
        await Expect(page.Locator("input[name='Input.UserName']")).ToBeVisibleAsync();
    }

    /// <summary>Checks the current page and every page a step opened for this assertion.</summary>
    [Then(@"^the access denied page is shown$")]
    public async Task AccessDeniedShown()
    {
        if (driver.ShownPages.Count == 0)
        {
            await driver.ExpectAccessDeniedAsync();
            return;
        }

        var shown = driver.ShownPages.Where(p => !p.Denied).Select(p => p.Path).ToList();
        Assert.True(shown.Count == 0, $"Not denied: {string.Join(", ", shown)}");
    }

    /// <summary>The administrator who arranges the data is the only member, and the one acting.</summary>
    [Given(@"^`Administrator` has exactly one member$")]
    public async Task AdministratorHasExactlyOneMember()
    {
        await driver.ActAsAdministratorAsync();
        Assert.Equal([SlotterDriver.AdminName], await AdministratorNamesAsync());
    }

    [When(@"^that member deletes their own account$")]
    public async Task DeletesOwnAccount()
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync("/account/manage/delete-personal-data");
        await page.GetByLabel(driver.Text("Field_Password")).FillAsync(SlotterDriver.Password);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("DeletePersonalData_Submit") }).ClickAsync();
    }

    /// <summary>The message is shown on the page and the account still exists as administrator.</summary>
    [Then(@"^the deletion is rejected with a message that at least one administrator is required$")]
    public async Task DeletionRejectedLastAdministrator()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Alert).Filter(new() { HasText = driver.Text("DeletePersonalData_LastAdministrator") })).ToBeVisibleAsync();
        Assert.Equal([SlotterDriver.AdminName], await AdministratorNamesAsync());
    }

    private async Task<List<string?>> AdministratorNamesAsync()
    {
        using var scope = driver.Server.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return (await users.GetUsersInRoleAsync(Roles.Administrator)).Select(u => u.UserName).ToList();
    }

    private static List<string> Permissions(string list) => Patterns.Quoted(list).Select(SlotterDriver.Permission).ToList();
}
