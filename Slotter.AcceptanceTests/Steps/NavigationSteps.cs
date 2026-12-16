using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Opening pages and the navigation menu.</summary>
[Binding]
public sealed class NavigationSteps(SlotterDriver driver)
{
    [When(@"^(?:""[^""]+""|the user|an anonymous visitor|a visitor who is not signed in) opens `([^`]+)`(?: by URL)?$")]
    [Given(@"^an anonymous visitor who opened `([^`]+)`$")]
    public async Task Open(string path)
    {
        await driver.GotoAsync(path);
    }

    [When(@"^the user opens the ""([^""]+)"" group$")]
    public async Task OpenNavGroup(string group)
    {
        var page = await driver.GotoAsync("/");
        await Navigation(page).GetByRole(AriaRole.Button, new() { Name = group }).ClickAsync();
    }

    [Then(@"^the administration navigation shows ""([^""]+)""$")]
    public async Task AdministrationEntryShown(string entry)
    {
        var page = await driver.PageAsync();
        await Navigation(page).GetByRole(AriaRole.Button, new() { Name = "Administration" }).ClickAsync();
        await EntryShown(entry);
    }

    [Then(@"^the navigation has an? ""([^""]+)"" entry$")]
    public async Task EntryShown(string entry) =>
        await Expect(NavLink(await driver.PageAsync(), entry)).ToBeVisibleAsync();

    [Then(@"^the navigation has no ""([^""]+)"" entry$")]
    public async Task EntryNotShown(string entry) =>
        await Expect(NavLink(await driver.PageAsync(), entry)).ToHaveCountAsync(0);

    [Then(@"^the ""([^""]+)"" entry is shown and the ""([^""]+)"" entry is not$")]
    public async Task OneEntryShownOtherNot(string shown, string hidden)
    {
        await EntryShown(shown);
        await EntryNotShown(hidden);
    }

    [Then(@"^the navigation shows none of (.+)$")]
    public async Task EntriesNotShown(string entries)
    {
        foreach (var entry in AccountSteps.Quoted(entries))
        {
            await EntryNotShown(entry);
        }
    }

    [Then(@"^no ""([^""]+)"" group is shown$")]
    public async Task GroupNotShown(string group)
    {
        var page = await driver.PageAsync();
        await Expect(NavLink(page, "Home")).ToBeVisibleAsync();
        await Expect(Navigation(page).GetByRole(AriaRole.Button, new() { Name = group })).ToHaveCountAsync(0);
    }

    [Then(@"^the ""([^""]+)"" group is expanded$")]
    public async Task GroupExpanded(string group)
    {
        var page = await driver.PageAsync();
        await Expect(Navigation(page).GetByRole(AriaRole.Button, new() { Name = group, Expanded = true })).ToBeVisibleAsync();
    }

    /// <summary>Browser tab title ("{title} | Slotter") and a heading of the page.</summary>
    [Then(@"^the page title is ""([^""]+)""$")]
    public async Task PageTitle(string title)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveTitleAsync($"{title} | Slotter");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = title, Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>The main navigation; the administration group is a navigation nested in it.</summary>
    private static ILocator Navigation(IPage page) => page.GetByRole(AriaRole.Navigation).First;

    private static ILocator NavLink(IPage page, string name) =>
        Navigation(page).GetByRole(AriaRole.Link, new() { Name = name, Exact = true });
}
