using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookables;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Option form: overrides, one open value, duplicating and moving values.</summary>
public sealed partial class ResourceSteps
{
    [Given(@"^the option ""([^""]+)"" with the values? ((?:""[^""]+""(?:, | and )?)+)$")]
    public Task OptionWithValues(string name, string values) => ArrangeOptionAsync(name, values, _ => Task.CompletedTask);

    [Given(@"^the option ""([^""]+)"" with the values? ((?:""[^""]+""(?:, | and )?)+) with price (\d+\.\d\d) per hour adding to the resource price$")]
    public Task OptionWithPrice(string name, string values, string price) =>
        ArrangeOptionAsync(name, values, v => Price(v, price));

    [Given(@"^the option ""([^""]+)"" with the value (""[^""]+"") restricted to the role ""([^""]+)""$")]
    public Task OptionWithRole(string name, string value, string role) => ArrangeOptionAsync(name, value, v => RoleAsync(v, role));

    [Given(@"^the option ""([^""]+)"" with the value (""[^""]+"") with slot length 1 day$")]
    public Task OptionWithSlot(string name, string value) => ArrangeOptionAsync(name, value, v =>
    {
        v.SlotMinutes = 1440;
        return Task.CompletedTask;
    });

    [Given(@"^the option ""([^""]+)"" with the value (""[^""]+"") with price (\d+\.\d\d) per hour restricted to the role ""([^""]+)""$")]
    public Task OptionWithPriceAndRole(string name, string value, string price, string role) =>
        ArrangeOptionAsync(name, value, async v =>
        {
            await Price(v, price);
            await RoleAsync(v, role);
        });

    /// <summary>Creates the option with the quoted <paramref name="values"/>; <paramref name="configureLast"/> sets up the last one.</summary>
    private async Task ArrangeOptionAsync(string name, string values, Func<ResourceOptionValue, Task> configureLast)
    {
        var list = Regex.Matches(values, @"""([^""]+)""").Select(m => new ResourceOptionValue { Name = m.Groups[1].Value }).ToList();
        await configureLast(list[^1]);
        await driver.OptionAsync(name, [.. list]);
        driver.Subject = name;
    }

    private static Task Price(ResourceOptionValue value, string price)
    {
        value.Price = decimal.Parse(price, CultureInfo.InvariantCulture);
        return Task.CompletedTask;
    }

    private async Task RoleAsync(ResourceOptionValue value, string role)
    {
        value.UsableByAll = false;
        value.Roles = [new ResourceOptionValueRole { RoleId = await driver.RoleAsync(role) }];
    }

    [Then(@"^the value shows no price, slot length, minimum duration, end rule or role input$")]
    public async Task NoOverrideInputs()
    {
        var page = await driver.PageAsync();
        var panel = OpenPanel(page);
        await Expect(panel.GetByLabel(driver.Text("ResOpt_Form_ValueName"), new() { Exact = true })).ToBeVisibleAsync();
        foreach (var key in new[] { "Res_Form_Price", "ResOpt_Form_SlotMinutes", "ResOpt_Form_MinDuration", "ResOpt_Form_EndRule", "Res_Form_Roles" })
        {
            await Expect(panel.GetByLabel(driver.Text(key), new() { Exact = true })).ToHaveCountAsync(0);
        }
    }

    [When(@"^the user turns on ""Overrides price"" for ""([^""]+)"", enters (\d+\.\d\d) per hour and saves$")]
    public async Task OverridePrice(string value, string price)
    {
        var page = await OpenOptionAsync(driver.Subject!);
        var panel = await OpenValueAsync(page, value);
        await Switch(panel, "ResOpt_Form_OverridesPrice").CheckAsync();
        await panel.GetByLabel(driver.Text("Res_Form_Price"), new() { Exact = true }).FillAsync(price);
        await SaveOptionAsync(page);
    }

    [When(@"^the user turns off ""Overrides slot length"" for ""([^""]+)"" and saves$")]
    public async Task SlotOff(string value)
    {
        var page = await OpenOptionAsync(driver.Subject!);
        var panel = await OpenValueAsync(page, value);
        await Switch(panel, "ResOpt_Form_OverridesSlot").UncheckAsync();
        await Expect(panel.GetByLabel(driver.Text("ResOpt_Form_SlotMinutes"), new() { Exact = true })).ToHaveCountAsync(0);
        await SaveOptionAsync(page);
    }

    [When(@"^the user opens the form of ""([^""]+)"" and opens ""([^""]+)""$")]
    public async Task OpenFormAndValue(string option, string value) => await OpenValueAsync(_form = await OpenOptionAsync(option), value);

    [When(@"^the user renames ""([^""]+)"" to ""([^""]+)"", opens ""([^""]+)"" and saves$")]
    public async Task RenameOpenSave(string value, string name, string other)
    {
        var page = _form = await OpenOptionAsync(driver.Subject!);
        var panel = await OpenValueAsync(page, value);
        await SlotterDriver.FillAsync(panel.GetByLabel(driver.Text("ResOpt_Form_ValueName"), new() { Exact = true }), name);
        await OpenValueAsync(page, other);
        await SaveOptionAsync(page);
    }

    [When(@"^the user duplicates ""([^""]+)"", renames the copy to ""([^""]+)"" and saves$")]
    public async Task Duplicate(string value, string name)
    {
        var page = await OpenOptionAsync(driver.Subject!);
        await Panel(page, value).GetByRole(AriaRole.Button, new() { Name = driver.Text("ResOpt_Form_Duplicate", value), Exact = true }).ClickAsync();
        var copy = OpenPanel(page).GetByLabel(driver.Text("ResOpt_Form_ValueName"), new() { Exact = true });
        await Expect(copy).ToHaveValueAsync(driver.Text("Common_CopyName", value));
        await SlotterDriver.FillAsync(copy, name);
        await SaveOptionAsync(page);
    }

    [When(@"^the user moves ""([^""]+)"" up and saves$")]
    public async Task MoveUp(string value)
    {
        var page = await OpenOptionAsync(driver.Subject!);
        await Panel(page, value).GetByRole(AriaRole.Button, new() { Name = driver.Text("ResOpt_Form_MoveUp", value), Exact = true }).ClickAsync();
        await Expect(page.GetByTestId("value-name").First).ToHaveTextAsync(value);
        await SaveOptionAsync(page);
    }

    [Then(@"^the value ""([^""]+)"" has the price (\d+\.\d\d) per hour adding to the resource price$")]
    public async Task HasPrice(string value, string price)
    {
        var saved = (await StoredOptionAsync(driver.Subject!)).Values.Single(v => v.Name == value);
        Assert.Equal((decimal.Parse(price, CultureInfo.InvariantCulture), PriceUnit.Hour, PriceMode.Adds), (saved.Price, saved.PriceUnit, saved.PriceMode));
    }

    [Then(@"^""([^""]+)"" has no slot length$")]
    public async Task HasNoSlot(string value) =>
        Assert.Null((await StoredOptionAsync(driver.Subject!)).Values.Single(v => v.Name == value).SlotMinutes);

    [Then(@"^""Only for selected roles"" is on for ""([^""]+)"" and shows ""([^""]+)""$")]
    public async Task RolesOn(string value, string role)
    {
        var panel = await OpenValueAsync(_form!, value);
        await Expect(Switch(panel, "ResOpt_Form_OnlyRoles")).ToBeCheckedAsync();
        await Expect(panel.GetByRole(AriaRole.Combobox, new() { Name = driver.Text("Res_Form_Roles"), Exact = true })).ToHaveValueAsync(role);
    }

    [Then(@"^""([^""]+)"" is closed and its summary shows ""([^""]+)""$")]
    public async Task ClosedWithSummary(string value, string summary)
    {
        var panel = Panel(_form!, value);
        await Expect(panel.GetByLabel(driver.Text("ResOpt_Form_ValueName"), new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(panel.GetByTestId("value-summary")).ToContainTextAsync(summary);
    }

    [Then(@"^the inputs of ""([^""]+)"" are shown and ""([^""]+)"" is closed$")]
    public async Task InputsShown(string value, string other)
    {
        await Expect(Panel(_form!, value).GetByLabel(driver.Text("ResOpt_Form_ValueName"), new() { Exact = true })).ToHaveValueAsync(value);
        await Expect(Panel(_form!, other).GetByTestId("value-summary")).ToBeVisibleAsync();
    }

    [Then(@"^the save is rejected$")]
    public async Task SaveRejected()
    {
        await Expect(_form!.GetByText(driver.Text("Res_Form_HasErrors"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(_form!).ToHaveURLAsync(new Regex(@"/resource-options/\d+$"));
    }

    [Then(@"^""([^""]+)"" is open with the message that the value name is used twice$")]
    public async Task OpenWithDuplicateMessage(string value)
    {
        var panel = OpenPanel(_form!);
        await Expect(panel.GetByLabel(driver.Text("ResOpt_Form_ValueName"), new() { Exact = true })).ToHaveValueAsync(value);
        await Expect(panel.GetByTestId("value-error")).ToBeVisibleAsync();
        await Expect(panel.Locator(".mud-alert")).ToContainTextAsync(driver.Text("Res_Err_ValueNameDuplicate", value));
    }

    [Then(@"^""([^""]+)"" has the value ""([^""]+)"" with price (\d+\.\d\d) per hour restricted to the role ""([^""]+)""$")]
    public async Task HasCopy(string option, string value, string price, string role)
    {
        var saved = (await StoredOptionAsync(option)).Values.Single(v => v.Name == value);
        Assert.Equal((decimal.Parse(price, CultureInfo.InvariantCulture), false), (saved.Price, saved.UsableByAll));
        Assert.Equal(driver.RoleId(role), Assert.Single(saved.Roles).RoleId);
    }

    [Then(@"^""([^""]+)"" comes directly after ""([^""]+)""$")]
    public async Task ComesAfter(string value, string before)
    {
        var names = (await StoredOptionAsync(driver.Subject!)).Values.Select(v => v.Name).ToList();
        Assert.Equal(names.IndexOf(before) + 1, names.IndexOf(value));
    }

    /// <summary>The value the scenario duplicated keeps its arranged price and role.</summary>
    private async Task ValueUnchangedAsync(string value)
    {
        var saved = (await StoredOptionAsync(driver.Subject!)).Values.Single(v => v.Name == value);
        Assert.Equal((2m, false), (saved.Price, saved.UsableByAll));
    }

    [Then(@"^the values of ""([^""]+)"" are in the order ((?:""[^""]+""(?:, )?)+)$")]
    public async Task ValuesInOrder(string option, string order) =>
        Assert.Equal(Regex.Matches(order, @"""([^""]+)""").Select(m => m.Groups[1].Value), (await StoredOptionAsync(option)).Values.Select(v => v.Name));

    private async Task<IPage> OpenOptionAsync(string name)
    {
        driver.Subject = name;
        await driver.ActAsync();
        var page = await driver.GotoAsync($"/resource-options/{driver.Option(name)}");
        // The form renders the option after loading it; input before that is overwritten.
        await Expect(page.GetByLabel(driver.Text("Res_Form_Name"), new() { Exact = true })).ToHaveValueAsync(name);
        return page;
    }

    private ILocator Panel(IPage page, string value) =>
        page.GetByTestId("option-value").Filter(new() { Has = page.GetByTestId("value-name").GetByText(value, new() { Exact = true }) });

    /// <summary>The value whose inputs are shown.</summary>
    private ILocator OpenPanel(IPage page) =>
        page.GetByTestId("option-value").Filter(new() { Has = page.GetByLabel(driver.Text("ResOpt_Form_ValueName"), new() { Exact = true }) });

    /// <summary>Opens <paramref name="value"/> unless it is open and returns its panel.</summary>
    private async Task<ILocator> OpenValueAsync(IPage page, string value)
    {
        var panel = Panel(page, value);
        var name = panel.GetByLabel(driver.Text("ResOpt_Form_ValueName"), new() { Exact = true });
        if (await name.CountAsync() == 0)
        {
            await panel.GetByTestId("value-name").ClickAsync();
        }

        await Expect(name).ToHaveValueAsync(value);
        return panel;
    }

    private ILocator Switch(ILocator panel, string key) => panel.GetByLabel(driver.Text(key), new() { Exact = true });

    private async Task SaveOptionAsync(IPage page) =>
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();

    /// <summary>The stored option, once the form saved and returned to the list.</summary>
    private async Task<ResourceOption> StoredOptionAsync(string name)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/resource-options$"));
        var id = driver.Option(name)!.Value;
        return (await driver.WithAsync<ResourceOptionService, ResourceOption?>(s => s.GetAsync(id)))!;
    }
}
