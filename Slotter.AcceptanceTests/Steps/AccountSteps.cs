using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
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

    private static List<string> Permissions(string list) => Patterns.Quoted(list).Select(SlotterDriver.Permission).ToList();
}
