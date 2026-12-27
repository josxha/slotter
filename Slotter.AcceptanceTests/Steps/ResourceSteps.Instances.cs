using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookables;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Resource form: instance names.</summary>
public sealed partial class ResourceSteps
{
    private static string[] InstanceList(string list) => [.. Regex.Matches(list, @"""([^""]+)""").Select(m => m.Groups[1].Value)];

    private static ILocator InstanceNameFields(IPage page) => page.GetByTestId("instance-name");

    [Given(@"^""([^""]+)"" has the instances ((?:""[^""]+""(?:, | and )?)+)$")]
    public async Task HasInstances(string name, string list)
    {
        var names = InstanceList(list);
        await driver.CreateResourceAsync(name, configure: r =>
        {
            r.Instances = names.Length;
            r.NamedInstances = [.. names.Select(n => new ResourceInstance { Name = n })];
        });
    }

    [When(@"^the user opens `/resources/\{id\}` for ""([^""]+)"" and sets the instances to (\d+)$")]
    public async Task SetsInstances(string name, string count)
    {
        _form = await OpenEditAsync(name);
        var field = _form.GetByLabel(driver.Text("Res_Form_Instances"), new() { Exact = true });
        await SlotterDriver.FillAsync(field, count);
        // The field takes the number when it loses the focus.
        await field.PressAsync("Tab");
    }

    [Then(@"^the instance names ((?:""[^""]+""(?:, | and )?)+) are shown$")]
    public async Task InstanceNamesShown(string list)
    {
        var page = _form ?? await driver.PageAsync();
        var names = InstanceList(list);
        await Expect(InstanceNameFields(page)).ToHaveCountAsync(names.Length);
        for (var i = 0; i < names.Length; i++)
        {
            await Expect(InstanceNameFields(page).Nth(i)).ToHaveValueAsync(names[i]);
        }
    }

    [When(@"^the user removes instance ""([^""]+)"" and saves$")]
    public async Task RemovesInstance(string instance)
    {
        var page = await OpenEditAsync(driver.Subject ?? driver.ResourceNames.Last());
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_RemoveInstance", instance), Exact = true }).ClickAsync();
        await SaveSuccessfullyAsync(page);
    }

    [Then(@"^""([^""]+)"" has (\d+) instances named ""([^""]+)"" and ""([^""]+)""$")]
    public async Task HasNamedInstances(string name, int count, string first, string second)
    {
        await using var db = await driver.DbAsync();
        var resource = await db.Resources.Include(r => r.NamedInstances).AsNoTracking().SingleAsync(r => r.Name == name);
        Assert.Equal(count, resource.Instances);
        Assert.Equal([first, second], resource.NamedInstances.OrderBy(i => i.Position).Select(i => i.Name));
    }

    [Then(@"^no instance name field is shown$")]
    public async Task NoInstanceNameField()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByLabel(driver.Text("Res_Form_Instances"), new() { Exact = true })).ToHaveValueAsync("1");
        await Expect(InstanceNameFields(page)).ToHaveCountAsync(0);
    }
}
