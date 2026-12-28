using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookables;
using Slotter.Time;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Resource form: durations with unit and new options created in the form.</summary>
public sealed partial class ResourceSteps
{
    /// <summary>The resource form a step left open for the next step, or null.</summary>
    private IPage? _form;

    /// <summary>The duration fields of the resource form as the scenarios name them.</summary>
    private const string Duration = "(cancellation deadline|booking horizon|slot length|minimum duration|buffer before|buffer after)";

    [Given(@"^""([^""]+)"" has the " + Duration + @" (\d+) minutes$")]
    public async Task HasDuration(string name, string field, int minutes)
    {
        await EnsureCatalogAsync();
        var admin = await driver.AdministratorAsync();
        using var scope = driver.Server.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ResourceService>();
        var resource = (await service.GetAsync(driver.Resource(name)))!;
        Action<int> set = field switch
        {
            "cancellation deadline" => m => resource.CancellationDeadlineMinutes = m,
            "booking horizon" => m => resource.BookingHorizonMinutes = m,
            "slot length" => m => resource.SlotMinutes = m,
            "minimum duration" => m => resource.MinDurationMinutes = m,
            "buffer before" => m => resource.BufferBeforeMinutes = m,
            _ => m => resource.BufferAfterMinutes = m,
        };
        set(minutes);
        Assert.True((await service.SaveAsync(admin, resource)).Succeeded);
    }

    [Given(@"^the option ""([^""]+)"" exists$")]
    public async Task OptionExists(string name)
    {
        await EnsureCatalogAsync();
        await driver.OptionAsync(name);
    }

    /// <summary>The form of the option <paramref name="name"/> if a step arranged one, otherwise of the resource.</summary>
    [When(@"^the user opens the form of ""([^""]+)""$")]
    public async Task OpenForm(string name) => _form = driver.Option(name) is not null ? await OpenOptionAsync(name) : await OpenEditAsync(name);

    [When(@"^the user enters the " + Duration + @" (\d+) (minutes?|hours?|days?) for ""([^""]+)"" and saves$")]
    public async Task EnterDuration(string field, string value, string unit, string name)
    {
        var page = await OpenEditAsync(name);
        await OverrideAsync(page, field switch
        {
            "cancellation deadline" => "Res_Form_OverridesCancellation",
            "booking horizon" => "Res_Form_OverridesBookingHorizon",
            "slot length" => "Res_Form_OverridesSlot",
            "minimum duration" => "Res_Form_OverridesMinDuration",
            _ => "Res_Form_OverridesBuffers",
        });
        await SlotterDriver.FillAsync(NumberField(page, field), value);
        await UnitField(page, field).ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = UnitText(ParseUnit(unit)), Exact = true }).ClickAsync();
        await Expect(UnitField(page, field)).ToHaveValueAsync(UnitText(ParseUnit(unit)));
        await SaveAsync(page);
        await Expect(page.GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })
            .Or(SlotterDriver.FieldError(page, NumberField(page, field)))).ToBeVisibleAsync();
    }

    /// <summary>Opens the form of <paramref name="name"/> and changes the price without saving.</summary>
    [When(@"^the user changes the price of ""([^""]+)"" to ([\d.]+)$")]
    public async Task ChangePriceWithoutSaving(string name, string price)
    {
        _form = await OpenEditAsync(name);
        await SlotterDriver.FillAsync(_form.GetByLabel(driver.Text("Res_Form_Price"), new() { Exact = true }), price);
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
    [Then(@"^""([^""]+)"" has the " + Duration + @" (\d+) minutes$")]
    public async Task HasDurationShown(string name, string field, int minutes)
    {
        await Expect((await driver.PageAsync()).GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        var page = await OpenEditAsync(name);
        var (value, unit) = TimeUnits.Split(minutes);
        await ExpectDurationAsync(page, field, value, unit);
    }

    [Then(@"^the " + Duration + @" shows (\d+) (minutes?|hours?|days?)$")]
    public async Task DurationShows(string field, int value, string unit) => await ExpectDurationAsync(_form!, field, value, ParseUnit(unit));

    [Then(@"^an error is shown at the cancellation deadline$")]
    public async Task DeadlineError()
    {
        var page = await driver.PageAsync();
        await Expect(SlotterDriver.FieldError(page, NumberField(page, "cancellation deadline")))
            .ToHaveTextAsync(driver.Text("Res_Err_CancellationDeadlineInvalid", DurationText(Resource.MaxCancellationDeadlineMinutes)));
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
        await Expect(page.GetByLabel(driver.Text("Res_Form_Price"), new() { Exact = true })).ToHaveValueAsync(price.ToString("N2", driver.Culture));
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

    /// <summary>
    /// A resource: its form shows the arranged price and no assigned option. Otherwise a value of the option the scenario edited (see
    /// <see cref="ValueUnchangedAsync"/>).
    /// </summary>
    [Then(@"^""([^""]+)"" is unchanged$")]
    public async Task Unchanged(string name)
    {
        if (!driver.ResourceNames.Contains(name))
        {
            await ValueUnchangedAsync(name);
            return;
        }

        var page = await OpenEditAsync(name);
        await Expect(page.GetByLabel(driver.Text("Res_Form_Price"), new() { Exact = true })).ToHaveValueAsync(_values[name][1]);
        await Expect(page.GetByText(driver.Text("Res_Form_NoOptions"), new() { Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>Turns on the override switch with the label of resx key <paramref name="key"/> unless it is on.</summary>
    private async Task OverrideAsync(IPage page, string key)
    {
        var toggle = page.GetByLabel(driver.Text(key), new() { Exact = true });
        if (!await toggle.IsCheckedAsync())
        {
            await toggle.CheckAsync();
        }

        await Expect(toggle).ToBeCheckedAsync();
    }

    private async Task ExpectDurationAsync(IPage page, string field, int value, TimeUnit unit)
    {
        await Expect(NumberField(page, field)).ToHaveValueAsync(value.ToString(driver.Culture));
        await Expect(UnitField(page, field)).ToHaveValueAsync(UnitText(unit));
    }

    private ILocator NumberField(IPage page, string field) => page.GetByLabel(driver.Text(field switch
    {
        "cancellation deadline" => "Res_Form_CancellationDeadline",
        "booking horizon" => "Res_Form_BookingHorizon",
        "slot length" => "Res_Form_SlotMinutes",
        "minimum duration" => "Res_Form_MinDuration",
        "buffer before" => "Res_Form_BufferBefore",
        _ => "Res_Form_BufferAfter",
    }), new() { Exact = true });

    /// <summary>The unit select in the field of the number; it has no label of its own.</summary>
    private ILocator UnitField(IPage page, string field) => page.Locator(".duration-field").Filter(new() { Has = NumberField(page, field) })
        .GetByRole(AriaRole.Combobox, new() { Name = driver.Text("Field_Unit"), Exact = true });

    private string UnitText(TimeUnit unit) => driver.Text($"TimeUnit_{unit}");

    /// <summary>A duration as error messages show it, e.g. "1 day".</summary>
    private string DurationText(int minutes)
    {
        var (value, unit) = TimeUnits.Split(minutes);
        return driver.Text($"Duration_{unit}_{(value == 1 ? "One" : "Other")}", value);
    }

    private static TimeUnit ParseUnit(string unit) => unit.TrimEnd('s') switch
    {
        "minute" => TimeUnit.Minutes,
        "hour" => TimeUnit.Hours,
        _ => TimeUnit.Days,
    };
}
