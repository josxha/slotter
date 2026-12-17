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

    [Given(@"^""(\w+)"" is signed in without any permission$")]
    public async Task SignedInWithoutPermission(string userName)
    {
        await driver.CreateUserAsync(userName, []);
        await driver.SignInAsync(userName);
    }

    [Given(@"^a signed-in user$")]
    public Task SignedInUser() => SignedInWithoutPermission(DefaultUser);

    /// <summary>The user holds every other permission, so a check of the wrong permission shows up.</summary>
    [Given(@"^a signed-in user without ""([^""]+)""$")]
    public async Task SignedInUserWithout(string permission)
    {
        await driver.CreateUserAsync(DefaultUser, Slotter.Authorization.Permissions.All.Except([SlotterDriver.Permission(permission)]).ToList());
        await driver.SignInAsync(DefaultUser);
    }

    [Given(@"^a user whose only (?:role has|permission is) ""([^""]+)""$")]
    public Task UserWithOnlyPermission(string permission) => driver.CreateUserAsync(DefaultUser, [SlotterDriver.Permission(permission)]);

    [When(@"^a signed-in user without roles views the navigation$")]
    public async Task UserWithoutRolesViewsNavigation()
    {
        await SignedInWithoutPermission(DefaultUser);
        await driver.GotoAsync("/");
    }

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
    [Then(@"^the visitor is redirected to the sign-in page$")]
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
        var pages = driver.OpenedPages.Count > 0 ? driver.OpenedPages.ToList() : [null];
        foreach (var path in pages)
        {
            var page = path is null ? await driver.PageAsync() : await driver.GotoAsync(path);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Access denied" })).ToBeVisibleAsync();
        }
    }

    private static List<string> Permissions(string list) => Patterns.Quoted(list).Select(SlotterDriver.Permission).ToList();
}
