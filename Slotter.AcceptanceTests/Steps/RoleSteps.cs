using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Role pages.</summary>
[Binding]
public sealed class RoleSteps(SlotterDriver driver)
{
    private string? _role;

    [When(@"^the user creates ""([^""]+)"", checks ""([^""]+)"" and saves$")]
    public async Task CreateRole(string name, string permission)
    {
        _role = name;
        var page = await driver.GotoAsync("/roles/new");
        await page.GetByLabel("Name").FillAsync(name);
        await page.GetByRole(AriaRole.Checkbox, new() { Name = permission }).CheckAsync();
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
