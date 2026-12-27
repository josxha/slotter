using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>"View as" in the user menu and the user form, the view banner and its messages (view-as-ui), through the browser.</summary>
[Binding]
[Scope(Feature = "view-as-ui")]
public sealed class ViewAsUiSteps(SlotterDriver driver)
{
    private async Task AdministratorAsync()
    {
        await driver.ActAsAdministratorAsync();
        await driver.SignInAsync(SlotterDriver.AdminName);
    }

    private async Task<IPage> OpenUserMenuAsync()
    {
        var page = await driver.PageAsync();
        await page.Locator($".mud-appbar button[title='{driver.Text("UserMenu_Open")}']").ClickAsync();
        return page;
    }

    private static ILocator MenuEntry(IPage page, string text) =>
        page.Locator(".mud-popover-open").GetByText(text, new() { Exact = true });

    // --- Start ---

    [Given(@"^a user who holds every permission but not ""View as roles"" and not ""View as users""$")]
    public Task UserWithoutViewPermissions() =>
        driver.CreateUserAsync(AccountSteps.DefaultUser, Permissions.All.Except([Permissions.ViewAsRoles, Permissions.ViewAsUsers]).ToList());

    [When(@"^the user opens the user menu$")]
    public async Task OpensUserMenu()
    {
        await driver.SignInAsync(driver.Actor!);
        await driver.GotoAsync("/");
        await OpenUserMenuAsync();
    }

    /// <summary>The profile entry shows that the menu is open.</summary>
    [Then(@"^it has no ""View as"" entry$")]
    public async Task NoViewAsEntry()
    {
        var page = await driver.PageAsync();
        await Expect(MenuEntry(page, driver.Text("UserMenu_Profile"))).ToBeVisibleAsync();
        await Expect(MenuEntry(page, driver.Text("UserMenu_ViewAs"))).ToHaveCountAsync(0);
    }

    [Given(@"^""(\w+)"" holds only ""([^""]+)"" and ""([^""]+)""$")]
    public Task HoldsOnly(string userName, string first, string second) =>
        driver.CreateUserAsync(userName, [SlotterDriver.Permission(first), SlotterDriver.Permission(second)]);

    [Given(@"^role ""([^""]+)"" holds ""([^""]+)"" and role ""([^""]+)"" holds ""([^""]+)""$")]
    public async Task TwoRoles(string first, string firstPermission, string second, string secondPermission)
    {
        await driver.CreateRoleAsync(first, [SlotterDriver.Permission(firstPermission)]);
        await driver.CreateRoleAsync(second, [SlotterDriver.Permission(secondPermission)]);
    }

    [When(@"^""(\w+)"" opens ""View as"" from the user menu$")]
    public async Task OpensViewAs(string userName)
    {
        await driver.SignInAsync(userName);
        await driver.GotoAsync("/");
        var page = await OpenUserMenuAsync();
        await MenuEntry(page, driver.Text("UserMenu_ViewAs")).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/view-as$"));
    }

    [Then(@"^""([^""]+)"" is offered and ""([^""]+)"" is not$")]
    public async Task RoleOffered(string offered, string hidden)
    {
        var form = (await driver.PageAsync()).GetByTestId("view-as-roles");
        await Expect(form.GetByText(offered, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(form.GetByText(hidden, new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Given(@"^an administrator$")]
    public Task AnAdministrator() => AdministratorAsync();

    [When(@"^the administrator selects roles ""([^""]+)"" and ""([^""]+)"" in ""View as"" and confirms$")]
    public async Task SelectsRoles(string first, string second)
    {
        await driver.RoleAsync(first);
        await driver.RoleAsync(second);
        await driver.StartRolesViewOnPageAsync(first, second);
    }

    [Then(@"^the home page is shown in the view as ""([^""]+)"" and ""([^""]+)""$")]
    public Task HomeInRolesView(string first, string second) => driver.ExpectHomeInViewAsync($"{first}, {second}");

    [When(@"^the administrator opens account ""(\w+)"" and chooses ""View as this user""$")]
    public async Task ChoosesViewAsThisUser(string userName)
    {
        await driver.AccountAsync(userName);
        await driver.StartUserViewInFormAsync(userName);
    }

    [Then(@"^the home page is shown in the view as ""(\w+)""$")]
    public Task HomeInUserView(string userName) => driver.ExpectHomeInViewAsync(userName);

    // --- Banner ---

    [Given(@"^an administrator views Slotter as (\w+) (\w+)$")]
    public async Task ViewsAsNamedUser(string firstName, string lastName)
    {
        var userName = firstName.ToLowerInvariant();
        await driver.AccountAsync(userName);
        await driver.SetNameAsync(userName, firstName, lastName);
        await AdministratorAsync();
        await driver.StartUserViewInFormAsync(userName);
    }

    [Given(@"^an administrator views Slotter as ""(\w+)""$")]
    public async Task ViewsAsUser(string userName)
    {
        await driver.AccountAsync(userName);
        await AdministratorAsync();
        await driver.StartUserViewInFormAsync(userName);
    }

    [Given(@"^an administrator views Slotter as role ""([^""]+)""$")]
    public Task ViewsAsRole(string role) => ViewsAsRoleOn(role, null);

    [Given(@"^an administrator views Slotter as role ""([^""]+)"" on `([^`]+)`$")]
    public async Task ViewsAsRoleOn(string role, string? path)
    {
        if (!driver.HasRole(role))
        {
            await driver.CreateRoleAsync(role, [Permissions.BookResources]);
        }

        await AdministratorAsync();
        await driver.StartRolesViewOnPageAsync(role);
        if (!string.IsNullOrEmpty(path))
        {
            await driver.GotoAsync(path);
        }
    }

    [When(@"^the administrator opens `([^`]+)`$")]
    public Task Opens(string path) => driver.GotoAsync(path);

    [Then(@"^the banner shows ""([^""]+)"" and ""([^""]+)""$")]
    public async Task BannerShows(string name, string end)
    {
        var banner = (await driver.PageAsync()).GetByTestId("view-banner");
        await Expect(banner.GetByTestId("view-banner-name")).ToHaveTextAsync(name);
        await Expect(banner.GetByRole(AriaRole.Button, new() { Name = end })).ToBeVisibleAsync();
    }

    [Then(@"^the user menu shows ""([^""]+)""$")]
    public async Task UserMenuShows(string text)
    {
        var page = await OpenUserMenuAsync();
        await Expect(page.GetByTestId("user-menu-view")).ToHaveTextAsync(text);
    }

    [When(@"^the administrator chooses ""End view""$")]
    public async Task EndsView() =>
        await (await driver.PageAsync()).GetByTestId("view-banner").GetByRole(AriaRole.Button, new() { Name = driver.Text("ViewAs_End") }).ClickAsync();

    [Then(@"^`([^`]+)` is shown without the banner$")]
    public async Task ShownWithoutBanner(string path)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(path)}(\\?.*)?$"));
        await Expect(page.GetByTestId("view-banner")).ToHaveCountAsync(0);
        await driver.ExpectNoAccessDeniedAsync();
    }

    // --- Messages ---

    [When(@"^the account ""(\w+)"" is deactivated and the administrator then opens `([^`]+)`$")]
    public async Task DeactivatedThenOpens(string userName, string path)
    {
        await driver.UpdateUserAsync(userName, u => u.IsDeactivated = true);
        await driver.GotoAsync(path);
    }

    [Then(@"^the status message says that the view has ended because it is no longer allowed$")]
    public async Task EndedMessage()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("view-ended")).ToHaveTextAsync(driver.Text("ViewAs_EndedNoLongerAllowed"));
        await Expect(page.GetByTestId("view-banner")).ToHaveCountAsync(0);
    }
}
