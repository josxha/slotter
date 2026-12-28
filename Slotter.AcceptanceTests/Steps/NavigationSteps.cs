using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Opening pages and the navigation menu.</summary>
[Binding]
public sealed class NavigationSteps(SlotterDriver driver)
{
    /// <summary>
    /// Signs the named user in first; a user no step arranged holds "book resources". Pages that list resources show "Laser cutter"
    /// and "Prusa MK4" if no step arranged any, so "all resources" means something.
    /// </summary>
    [When(@"^""(\w+)"" opens `([^`]+)`$")]
    public async Task UserOpens(string userName, string path)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        if (driver.BeforeOpen is { } arrange)
        {
            await arrange(path);
        }

        if ((path.StartsWith("/calendar") || path.StartsWith("/book")) && driver.ResourceNames.Count == 0)
        {
            await driver.CreateResourceAsync("Laser cutter");
            await driver.CreateResourceAsync("Prusa MK4");
        }

        await driver.SignInAsync(userName);
        await driver.GotoAsync(path);
    }

    [When(@"^the user opens `(/[^`]*)`$")]
    public Task TheUserOpens(string path) => UserOpens(driver.Actor ?? AccountSteps.DefaultUser, path);

    /// <summary>
    /// Account "authorized" with every permission, so the page itself is shown and not the access denied page. Its own account,
    /// so a user arranged with fewer permissions is not reused.
    /// </summary>
    [Given(@"^an authorized user opens `([^`]+)`$")]
    [When(@"^an authorized user opens `([^`]+)`$")]
    public async Task AuthorizedUserOpens(string path)
    {
        if (!driver.HasUser(AuthorizedUser))
        {
            await driver.EnsureUserAsync(AuthorizedUser, [.. Permissions.All]);
            if (driver.LocalSignInOff)
            {
                await driver.MoveToDirectoryAsync(AuthorizedUser);
            }
        }

        await UserOpens(AuthorizedUser, path);
    }

    private const string AuthorizedUser = "authorized";

    [When(@"^the user opens any page$")]
    public Task TheUserOpensAnyPage() => TheUserOpens("/");

    [When(@"^a visitor who is not signed in opens `([^`]+)`$")]
    public Task VisitorOpens(string path) => driver.GotoAsync(path);

    /// <summary>Opens each page and records whether it showed the access denied page.</summary>
    [When(@"^the user opens ((?:`[^`]+`, )*`[^`]+` or `[^`]+`)$")]
    public async Task OpensPages(string paths)
    {
        await driver.SignInAsync(driver.Actor ?? AccountSteps.DefaultUser);
        foreach (var path in System.Text.RegularExpressions.Regex.Matches(paths, "`([^`]+)`").Select(m => m.Groups[1].Value))
        {
            await driver.GotoAsync(path);
            driver.ShownPages.Add((path, await driver.IsAccessDeniedAsync()));
        }
    }

    [Then(@"^the navigation has no ""([^""]+)"" entry$")]
    public Task NoEntry(string entry) => EntryNotShown(entry);

    [Then(@"^the navigation has an? ""([^""]+)"" entry$")]
    public Task HasEntry(string entry) => EntryShown(entry);

    [Then(@"^the (.+) entry is shown and the (.+) entry is not$")]
    public async Task OneEntryShownOtherNot(string shown, string hidden)
    {
        await Expect(NavLink(await driver.PageAsync(), shown)).ToBeVisibleAsync();
        await EntryNotShown(hidden);
    }

    [Then(@"^the ""([^""]+)"" entry is shown$")]
    public async Task EntryShown(string entry) => await Expect(NavLink(await driver.PageAsync(), entry)).ToBeVisibleAsync();

    [Then(@"^the main navigation shows ""([^""]+)""$")]
    public Task MainNavigationShows(string entry) => EntryShown(entry);

    /// <summary>No management entries: there is no group or submenu any more, so "administration group" means a category heading.</summary>
    [Then(@"^the main navigation shows ""([^""]+)"" and no administration group is shown$")]
    [Then(@"^the navigation shows ""([^""]+)"" and no category heading$")]
    public async Task EntryShownWithoutCategory(string entry)
    {
        await EntryShown(entry);
        await NoCategoryHeading();
    }

    /// <summary>"Home" is shown first, so the menu has rendered.</summary>
    [Then(@"^no category heading is shown$")]
    public async Task NoCategoryHeading()
    {
        var page = await driver.PageAsync();
        await Expect(NavLink(page, "Home")).ToBeVisibleAsync();
        await Expect(Navigation(page).GetByTestId("nav-category")).ToHaveCountAsync(0);
    }

    /// <summary>The heading names the group of entries that follows it; no click is needed to show the entry.</summary>
    [Then(@"^the ""([^""]+)"" entry is shown under the heading ""([^""]+)""$")]
    public async Task EntryUnderHeading(string entry, string heading)
    {
        var page = await driver.PageAsync();
        var category = Navigation(page).GetByTestId("nav-category")
            .Filter(new() { Has = page.GetByTestId("nav-category-heading").GetByText(heading, new() { Exact = true }) });
        await Expect(category.GetByRole(AriaRole.Link, new() { NameRegex = Patterns.IgnoreCase(entry) })).ToBeVisibleAsync();
    }

    [Then(@"^the page title is ""([^""]+)""$")]
    public Task PageTitle(string title) => EntryAndTitleRead(title);

    [Then(@"^the administration navigation shows ""([^""]+)"" and none of the resource entries$")]
    public async Task AdministrationShowsOnly(string entry)
    {
        var page = await driver.PageAsync();
        await Expect(NavLink(page, entry)).ToBeVisibleAsync();
        foreach (var resourceEntry in new[] { "Resources", "Resource groups", "Options", "Booking fields" })
        {
            await EntryNotShown(resourceEntry);
        }
    }

    /// <summary>English, then the same page in German.</summary>
    [Then(@"^the navigation entry and the page title read ""([^""]+)"" \(German ""([^""]+)""\)$")]
    public async Task EntryAndTitle(string english, string german)
    {
        var path = new Uri((await driver.PageAsync()).Url).PathAndQuery;
        await EntryAndTitleRead(english);
        await driver.SwitchLocaleAsync("de-DE");
        await driver.GotoAsync(path);
        await EntryAndTitleRead(german);
    }

    private async Task EntryAndTitleRead(string title)
    {
        await driver.ExpectNoAccessDeniedAsync();
        var page = await driver.PageAsync();
        await Expect(page).ToHaveTitleAsync($"{title} | Slotter");
        await Expect(Content(page).GetByRole(AriaRole.Heading, new() { Name = title, Exact = true })).ToBeVisibleAsync();
        await Expect(NavLink(page, title)).ToBeVisibleAsync();
    }

    private async Task EntryNotShown(string entry) => await Expect(NavLink(await driver.PageAsync(), entry)).ToHaveCountAsync(0);

    /// <summary>The main navigation.</summary>
    internal static ILocator Navigation(IPage page) => page.GetByRole(AriaRole.Navigation).First;

    /// <summary>The page content without the navigation, whose category headings can have the same name as a page heading.</summary>
    internal static ILocator Content(IPage page) => page.Locator(".mud-main-content");

    internal static ILocator NavLink(IPage page, string name) =>
        Navigation(page).GetByRole(AriaRole.Link, new() { NameRegex = Patterns.IgnoreCase(name) });
}
