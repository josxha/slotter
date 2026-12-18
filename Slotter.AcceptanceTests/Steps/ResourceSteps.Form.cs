using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookables;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Resource form: cancellation deadline with unit and new options created in the form.</summary>
public sealed partial class ResourceSteps
{
    /// <summary>The resource form a step left open for the next step, or null.</summary>
    private IPage? _form;

    [Given(@"^""([^""]+)"" has the cancellation deadline (\d+) minutes$")]
    public async Task HasDeadline(string name, int minutes)
    {
        await EnsureCatalogAsync();
        var admin = await driver.AdministratorAsync();
        using var scope = driver.Server.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ResourceService>();
        var resource = (await service.GetAsync(driver.Resource(name)))!;
        resource.CancellationDeadlineMinutes = minutes;
        Assert.True((await service.SaveAsync(admin, resource)).Succeeded);
    }

    [Given(@"^the option ""([^""]+)"" exists$")]
    public async Task OptionExists(string name)
    {
        await EnsureCatalogAsync();
        await driver.OptionAsync(name);
    }

    [When(@"^the user opens the form of ""([^""]+)""$")]
    public async Task OpenForm(string name) => _form = await OpenEditAsync(name);

    [When(@"^the user enters the cancellation deadline (\d+) (minutes?|hours?|days?) for ""([^""]+)"" and saves$")]
    public async Task EnterDeadline(string value, string unit, string name)
    {
        var page = await OpenEditAsync(name);
        await SlotterDriver.FillAsync(DeadlineField(page), value);
        await UnitField(page).ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = UnitText(unit), Exact = true }).ClickAsync();
        await Expect(UnitField(page)).ToHaveValueAsync(UnitText(unit));
        await SaveAsync(page);
        await Expect(page.GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })
            .Or(SlotterDriver.FieldError(page, DeadlineField(page)))).ToBeVisibleAsync();
    }

    /// <summary>Opens the form of <paramref name="name"/> and changes the price without saving.</summary>
    [When(@"^the user changes the price of ""([^""]+)"" to ([\d.]+)$")]
    public async Task ChangePriceWithoutSaving(string name, string price)
    {
        _form = await OpenEditAsync(name);
        await SlotterDriver.FillAsync(_form.GetByLabel(driver.Text("Res_Form_Price")), price);
    }

    /// <summary>Uses the form a previous step opened, otherwise the form of the scenario's resource.</summary>
    [When(@"^the user adds the new option ""([^""]+)"" with the value ""([^""]+)""$")]
    public Task AddNewOption(string option, string value) => AddNewOptionAsync(option, value, save: false);

    [When(@"^the user adds the new option ""([^""]+)"" with the value ""([^""]+)"" and saves$")]
    public Task AddNewOptionAndSave(string option, string value) => AddNewOptionAsync(option, value, save: true);

    private async Task AddNewOptionAsync(string option, string value, bool save)
    {
        if (_form is null)
        {
            await EnsureCatalogAsync();
            _form = await OpenEditAsync(driver.Subject!);
        }

        var page = _form;
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_NewOption"), Exact = true }).ClickAsync();
        var row = page.Locator(".new-option").Last;
        await SlotterDriver.FillAsync(row.GetByLabel(driver.Text("Res_Form_NewOptionName"), new() { Exact = true }), option);
        var values = row.GetByLabel(driver.Text("Res_Form_NewOptionValues"), new() { Exact = true });
        // Typed key by key: the input adds a value on Enter only.
        await values.PressSequentiallyAsync(value);
        await Expect(values).ToHaveValueAsync(value);
        await values.PressAsync("Enter");
        await Expect(row.Locator(".mud-chip").GetByText(value, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(values).ToHaveValueAsync("");
        if (save)
        {
            await SaveAsync(page);
            await Expect(page.GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })
                .Or(row.Locator(".mud-alert"))).ToBeVisibleAsync();
        }
    }

    [When(@"^the user leaves the resource form without saving$")]
    public async Task LeaveForm()
    {
        var page = _form!;
        await page.GetByRole(AriaRole.Link, new() { Name = driver.Text("Res_Form_Back"), Exact = true }).Last.ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/resources$"));
        _form = null;
    }

    /// <summary>The form shows the stored minutes; the largest dividing unit is checked by the "Shown in …" scenarios.</summary>
    [Then(@"^""([^""]+)"" has the cancellation deadline (\d+) minutes$")]
    public async Task HasDeadlineShown(string name, int minutes)
    {
        await Expect((await driver.PageAsync()).GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        var page = await OpenEditAsync(name);
        var (value, unit) = DeadlineUnits.Split(minutes);
        await ExpectDeadlineAsync(page, value, unit);
    }

    [Then(@"^the cancellation deadline shows (\d+) (minutes?|hours?|days?)$")]
    public async Task DeadlineShows(int value, string unit) => await ExpectDeadlineAsync(_form!, value, ParseUnit(unit));

    [Then(@"^an error is shown at the cancellation deadline$")]
    public async Task DeadlineError()
    {
        var page = await driver.PageAsync();
        await Expect(SlotterDriver.FieldError(page, DeadlineField(page)))
            .ToHaveTextAsync(driver.Text("Res_Err_CancellationDeadlineInvalid", Resource.MaxCancellationDeadlineMinutes / (int)DeadlineUnit.Days,
                Resource.MaxCancellationDeadlineMinutes));
    }

    [Then(@"^the option ""([^""]+)"" exists with the value ""([^""]+)"" and price ([\d.]+)$")]
    public async Task OptionExistsWithValue(string option, string value, decimal price)
    {
        var page = await driver.GotoAsync("/resource-options");
        var text = $"{Regex.Escape(value)}: \\D*{Regex.Escape(price.ToString("N2", driver.Culture))}";
        await Expect(ListSteps.Row(page, option)).ToContainTextAsync(new Regex(text));
    }

    [Then(@"^""([^""]+)"" has ""([^""]+)"" assigned and the price ([\d.]+)$")]
    public async Task HasOptionAndPrice(string name, string option, decimal price)
    {
        var page = await OpenEditAsync(name);
        await Expect(page.GetByLabel(driver.Text("Res_Form_Price"))).ToHaveValueAsync(price.ToString("N2", driver.Culture));
        await Expect(page.GetByLabel(driver.Text("Res_Form_Option"), new() { Exact = true })).ToHaveValueAsync(option);
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = driver.Text("Res_Form_OptionRequired") })).Not.ToBeCheckedAsync();
    }

    [Then(@"^no option ""([^""]+)"" exists$")]
    public async Task NoOption(string option)
    {
        var page = await driver.GotoAsync("/resource-options");
        await Expect(page.GetByText(driver.Text("ResOpt_List_Empty")).Or(page.Locator("table"))).ToBeVisibleAsync();
        await Expect(ListSteps.Row(page, option)).ToHaveCountAsync(0);
    }

    [Then(@"^the save is rejected with a message at the new option$")]
    public async Task RejectedAtNewOption()
    {
        var page = _form!;
        await Expect(page.GetByText(driver.Text("Res_Form_HasErrors"), new() { Exact = true })).ToBeVisibleAsync();
        var name = await page.Locator(".new-option").Last.GetByLabel(driver.Text("Res_Form_NewOptionName"), new() { Exact = true }).InputValueAsync();
        await Expect(page.Locator(".new-option").Last.Locator(".mud-alert")).ToHaveTextAsync(driver.Text("Res_Err_NameDuplicate", name));
    }

    /// <summary>The form of the resource shows the arranged price and no assigned option.</summary>
    [Then(@"^""([^""]+)"" is unchanged$")]
    public async Task Unchanged(string name)
    {
        var page = await OpenEditAsync(name);
        await Expect(page.GetByLabel(driver.Text("Res_Form_Price"))).ToHaveValueAsync(_values[name][1]);
        await Expect(page.GetByText(driver.Text("Res_Form_NoOptions"), new() { Exact = true })).ToBeVisibleAsync();
    }

    private async Task ExpectDeadlineAsync(IPage page, int value, DeadlineUnit unit)
    {
        await Expect(DeadlineField(page)).ToHaveValueAsync(value.ToString(driver.Culture));
        await Expect(UnitField(page)).ToHaveValueAsync(driver.Text($"Res_DeadlineUnit_{unit}"));
    }

    private ILocator DeadlineField(IPage page) => page.GetByLabel(driver.Text("Res_Form_CancellationDeadline"), new() { Exact = true });

    private ILocator UnitField(IPage page) => page.GetByLabel(driver.Text("Res_Form_DeadlineUnit"), new() { Exact = true });

    private string UnitText(string unit) => driver.Text($"Res_DeadlineUnit_{ParseUnit(unit)}");

    private static DeadlineUnit ParseUnit(string unit) => unit.TrimEnd('s') switch
    {
        "minute" => DeadlineUnit.Minutes,
        "hour" => DeadlineUnit.Hours,
        _ => DeadlineUnit.Days,
    };
}
