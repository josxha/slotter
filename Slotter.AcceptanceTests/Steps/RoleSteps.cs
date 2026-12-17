using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Role pages.</summary>
[Binding]
public sealed class RoleSteps(SlotterDriver driver)
{
    private string? _role;

    /// <summary>A user no step arranged holds "manage roles" and the permission to grant.</summary>
    [When(@"^the user creates ""([^""]+)"", checks ""([^""]+)"" and saves$")]
    public async Task CreateRole(string name, string permission)
    {
        _role = name;
        await driver.EnsureUserAsync(AccountSteps.DefaultUser, Permissions.ManageRoles, SlotterDriver.Permission(permission));
        await driver.SignInAsync(driver.Actor!);
        var page = await driver.GotoAsync("/roles/new");
        await SlotterDriver.FillAsync(page.GetByLabel("Name"), name);
        await page.GetByRole(AriaRole.Checkbox, new() { NameRegex = Patterns.IgnoreCase(permission) }).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
    }

    [Then(@"^the role is saved and a success message is shown$")]
    public async Task RoleSaved()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText($"Role \"{_role}\" saved.")).ToBeVisibleAsync();
        await driver.GotoAsync("/roles");
        await Expect(page.GetByRole(AriaRole.Cell, new() { Name = _role, Exact = true })).ToBeVisibleAsync();
    }
}
