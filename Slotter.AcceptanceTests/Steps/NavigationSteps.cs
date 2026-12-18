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
    private string? _group;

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
    [When(@"^an authorized user opens `([^`]+)`$")]
    public async Task AuthorizedUserOpens(string path)
    {
        await driver.EnsureUserAsync(AuthorizedUser, [.. Permissions.All]);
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

    [When(@"^the user opens the ""([^""]+)"" group$")]
    public async Task OpenGroup(string group)
    {
        var page = await OpenHomeAsync();
        await Navigation(page).GetByRole(AriaRole.Button, new() { Name = group }).ClickAsync();
    }

    /// <summary>The roles page needs "manage roles", which a user no step arranged gets.</summary>
    [When(@"^a user opens a page of the ""([^""]+)"" group$")]
    public async Task OpenPageOfGroup(string group)
    {
        _group = group;
        await driver.EnsureUserAsync(AccountSteps.DefaultUser, Permissions.ManageRoles);
        await driver.SignInAsync(AccountSteps.DefaultUser);
        await driver.GotoAsync("/roles");
    }

    [Then(@"^the group is expanded$")]
    public async Task GroupExpanded() =>
        await Expect(Navigation(await driver.PageAsync()).GetByRole(AriaRole.Button, new() { Name = _group, Expanded = true })).ToBeVisibleAsync();

    [Then(@"^the navigation has no ""([^""]+)"" entry$")]
    public Task NoEntry(string entry) => EntryNotShown(entry);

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

    [Then(@"^the main navigation shows ""([^""]+)"" and no administration group is shown$")]
    public async Task MainNavigationShowsWithoutAdministration(string entry)
    {
        await EntryShown(entry);
        await GroupNotShown("Administration");
    }

    [Then(@"^no ""([^""]+)"" group is shown$")]
    public async Task GroupNotShown(string group)
    {
        var page = await driver.PageAsync();
        await Expect(NavLink(page, "Home")).ToBeVisibleAsync();
        await Expect(Navigation(page).GetByRole(AriaRole.Button, new() { Name = group })).ToHaveCountAsync(0);
    }

    [Then(@"^the page title is ""([^""]+)""$")]
    public Task PageTitle(string title) => EntryAndTitleRead(title);

    [Then(@"^the administration navigation shows ""([^""]+)"" only$")]
    public async Task AdministrationShowsOnlyEntry(string entry)
    {
        var page = await driver.PageAsync();
        var group = Navigation(page).GetByRole(AriaRole.Button, new() { Name = "Administration" });
        // A page of the group opens it expanded; a click would collapse it.
        if (await group.GetAttributeAsync("aria-expanded") != "true")
        {
            await group.ClickAsync();
        }

        await Expect(NavLink(page, entry)).ToBeVisibleAsync();
        // The button controls the collapsible list of the group's entries.
        var entries = page.Locator($"[id='{await group.GetAttributeAsync("aria-controls")}']").GetByRole(AriaRole.Link);
        await Expect(entries).ToHaveCountAsync(1);
    }

    [Then(@"^the administration navigation shows ""([^""]+)"" and none of the resource entries$")]
    public async Task AdministrationShowsOnly(string entry)
    {
        var page = await driver.PageAsync();
        await Navigation(page).GetByRole(AriaRole.Button, new() { Name = "Administration" }).ClickAsync();
        await Expect(NavLink(page, entry)).ToBeVisibleAsync();
        foreach (var resourceEntry in new[] { "Resources", "Resource groups", "Options" })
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
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = title, Exact = true })).ToBeVisibleAsync();
        await Expect(NavLink(page, title)).ToBeVisibleAsync();
    }

    private async Task EntryNotShown(string entry) => await Expect(NavLink(await driver.PageAsync(), entry)).ToHaveCountAsync(0);

    private async Task<IPage> OpenHomeAsync()
    {
        await driver.SignInAsync(driver.Actor ?? AccountSteps.DefaultUser);
        return await driver.GotoAsync("/");
    }

    /// <summary>The main navigation; the administration group is a navigation nested in it.</summary>
    internal static ILocator Navigation(IPage page) => page.GetByRole(AriaRole.Navigation).First;

    internal static ILocator NavLink(IPage page, string name) =>
        Navigation(page).GetByRole(AriaRole.Link, new() { NameRegex = Patterns.IgnoreCase(name) });
}
