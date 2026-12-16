using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Accounts, permissions and sign-in.</summary>
[Binding]
public sealed class AccountSteps(SlotterDriver driver)
{
    /// <summary>The user acting in steps that say "the user" or "a user".</summary>
    private const string DefaultUser = "user";

    // "jdoe" holds "book resources"; "max" holds "book for others" but not "book resources";
    // "desk" holds "View bookings" and "book resources".
    [Given(@"^""([^""]+)"" holds ((?:(?! but not ).)+)$")]
    public Task UserHolds(string userName, string permissions) => UserHoldsButNot(userName, permissions, "");

    [Given(@"^""([^""]+)"" holds (.+) but not (.+)$")]
    public Task UserHoldsButNot(string userName, string permissions, string notHeld)
    {
        var held = Quoted(permissions).Select(SlotterDriver.Permission).ToList();
        var excluded = Quoted(notHeld).Select(SlotterDriver.Permission).ToList();
        if (held.Intersect(excluded).Any())
        {
            throw new ArgumentException($"\"{userName}\" cannot hold and not hold the same permission.");
        }

        return driver.CreateUserAsync(userName, held);
    }

    [Given(@"^""([^""]+)"" (?:has an account|is a user) without any permission$")]
    public Task UserWithoutPermission(string userName) => driver.CreateUserAsync(userName, []);

    [Given(@"^""([^""]+)"" is signed in without any permission$")]
    public async Task SignedInWithoutPermission(string userName)
    {
        await driver.CreateUserAsync(userName, []);
        await SignInAsync(userName);
    }

    [Given(@"^a signed-in user without (?:roles|any permission)$")]
    public Task SignedInUserWithoutPermission() => SignedInWithoutPermission(DefaultUser);

    /// <summary>The user holds every other permission, so a check of the wrong permission shows up.</summary>
    [Given(@"^a signed-in user without ""([^""]+)""$")]
    public async Task SignedInUserWithout(string permission)
    {
        await driver.CreateUserAsync(DefaultUser, Permissions.All.Except([SlotterDriver.Permission(permission)]).ToList());
        await SignInAsync(DefaultUser);
    }

    [Given(@"^a (?:signed-in )?user whose only (?:role has|permission is) ""([^""]+)""$")]
    public async Task UserWithOnlyPermission(string permission)
    {
        await driver.CreateUserAsync(DefaultUser, [SlotterDriver.Permission(permission)]);
        await SignInAsync(DefaultUser);
    }

    [Given(@"^""([^""]+)"" is signed in$")]
    [When(@"^""([^""]+)"" signs in$")]
    public async Task SignInAsync(string userName)
    {
        var page = await driver.GotoAsync("/account/login");
        await SubmitLoginAsync(page, userName);
        await Expect(page).Not.ToHaveURLAsync(new Regex("/account/login"));
    }

    [When(@"^the visitor signs in as ""([^""]+)""$")]
    public async Task VisitorSignsIn(string userName)
    {
        // Continues on the sign-in page the visitor was redirected to, so the return URL is kept.
        var page = await driver.PageAsync();
        await SubmitLoginAsync(page, userName);
    }

    [Given(@"^the UI language is (English|German)$")]
    public void UiLanguage(string language) => driver.Locale = language == "German" ? "de-DE" : "en-US";

    [Then(@"^the sign-in page is shown$")]
    public async Task SignInPageShown()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/account/login"));
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Log in", Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^the access denied page is shown$")]
    public async Task AccessDeniedShown()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Access denied" })).ToBeVisibleAsync();
    }

    private static async Task SubmitLoginAsync(IPage page, string userName)
    {
        // Field names instead of labels, so signing in works in every UI language.
        var form = page.Locator("form").Filter(new() { Has = page.Locator("input[name='Input.UserName']") });
        await form.Locator("input[name='Input.UserName']").FillAsync(userName);
        await form.Locator("input[name='Input.Password']").FillAsync(SlotterDriver.Password);
        await form.Locator("button[type='submit']").ClickAsync();
    }

    internal static IEnumerable<string> Quoted(string text) => Regex.Matches(text, "\"([^\"]+)\"").Select(m => m.Groups[1].Value);
}
