using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Resource pages. Scenarios that arrange no resources use the catalog of "List resources": "Laser cutter" (group "Laser cutting",
/// 5.00, 1 instance, role "Laser"), the set "Prusa MK4" (group "3D printing", 1.00, members "Prusa MK4 1" … "Prusa MK4 4", all users) and "Coffee machine" (group "Kitchen"),
/// all open by the opening hours "Lab". Steps that assign the option "Material" create it.
/// </summary>
[Binding]
[Scope(Feature = "resource-management-ui")]
public sealed partial class ResourceSteps(SlotterDriver driver)
{
    private const string Catalog = """
        "Laser cutter" (group "Laser cutting", 5.00, 1, "Lab", role "Laser"), the set "Prusa MK4" (group "3D printing", 1.00, 4 members, "Lab", all) and "Coffee machine" (group "Kitchen")
        """;

    /// <summary>List columns by resx key of their title, in the order of a value list.</summary>
    private static readonly string[] Columns = ["Res_Col_Group", "Res_Col_Price", "Res_Col_Instances", "Res_Col_Schedule", "Res_Col_Access"];

    /// <summary>Cell texts each arranged resource shows in the list, for "with these values".</summary>
    private readonly Dictionary<string, string[]> _values = new();

    /// <summary>Number of members of each arranged set.</summary>
    private readonly Dictionary<string, int> _members = new();

    private const string Owner = "jdoe";

    /// <summary>Opening the resource list shows the catalog if no step arranged resources.</summary>
    [BeforeScenario]
    public void ArrangeCatalogOnOpen() =>
        driver.BeforeOpen = path => path == "/resources" ? EnsureCatalogAsync() : Task.CompletedTask;

    [Given(@"^((?:(?:the set )?""[^""]+"" \([^)]*\)(?:, | and )?)+)$")]
    public async Task Resources(string list)
    {
        foreach (Match item in Regex.Matches(list, @"""([^""]+)"" \(([^)]*)\)"))
        {
            await CreateAsync(item.Groups[1].Value, item.Groups[2].Value.Split(", "));
        }
    }

    [Then(@"^the order is (.*"" with its members.*?)(?: with these values)?$")]
    public async Task OrderWithMembers(string list)
    {
        var expected = new List<string>();
        foreach (Match item in Regex.Matches(list, @"""([^""]+)""( with its members)?"))
        {
            expected.Add(item.Groups[1].Value);
            if (item.Groups[2].Success)
            {
                expected.AddRange(Enumerable.Range(1, _members[item.Groups[1].Value]).Select(i => $"{item.Groups[1].Value} {i}"));
            }
        }

        var page = await driver.PageAsync();
        List<string> listed = [];
        for (var attempt = 0; attempt < 50 && !listed.SequenceEqual(expected); attempt++)
        {
            await page.WaitForTimeoutAsync(attempt == 0 ? 0 : 100);
            listed = (await ListSteps.DataRows(page).Locator("td:first-child").AllInnerTextsAsync()).Select(t => t.Trim()).ToList();
        }

        Assert.Equal(expected, listed);
        await ExpectArrangedValuesAsync(page, expected);
        foreach (var member in expected.Where(n => !_values.ContainsKey(n)))
        {
            var set = _members.Keys.Single(k => member.StartsWith(k + " ", StringComparison.Ordinal));
            await Expect(ListSteps.Row(page, member)).ToContainTextAsync(driver.Text("Res_List_MemberOf", set));
        }
    }

    [Given(@"^resources ((?:""[^""]+"", )*""[^""]+"" and ""[^""]+"")$")]
    public async Task PlainResources(string names)
    {
        foreach (var name in Patterns.Quoted(names))
        {
            await driver.CreateResourceAsync(name);
        }
    }

    [Given(@"^a resource ""([^""]+)"" with the option ""([^""]+)"" and the access role ""([^""]+)""$")]
    public async Task ResourceWithOptionAndRole(string name, string option, string role)
    {
        var optionId = await driver.OptionAsync(option);
        await driver.RoleAsync(role);
        await driver.CreateResourceAsync(name, accessRoles: [role],
            configure: r => r.Options = [new ResourceOptionAssignment { OptionId = optionId }]);
        driver.Subject = name;
    }

    [Given(@"^""([^""]+)"" has (\d+) bookings$")]
    public async Task HasBookings(string name, int count)
    {
        await EnsureCatalogAsync();
        await OwnerAsync();
        for (var i = 0; i < count; i++)
        {
            await driver.BookAsync(Owner, name, Tomorrow(12 + i), Tomorrow(13 + i));
        }
    }

    /// <summary>Scenarios about the currency price "Coffee machine" at 1.50.</summary>
    [Given(@"^the setting `App:Currency` is `([^`]+)`$")]
    public void Currency(string currency)
    {
        driver.Configure("App:Currency", currency);
        _coffeePrice = 1.5m;
    }

    private decimal? _coffeePrice;

    [When(@"^the user filters by ""([^""]+)""$")]
    public async Task FilterByGroup(string group)
    {
        var page = await OpenListAsync();
        await page.GetByLabel(driver.Text("Res_List_FilterGroup")).ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = group, Exact = true }).ClickAsync();
    }

    [When(@"^the user clicks delete on ""([^""]+)""$")]
    public async Task ClickDelete(string name)
    {
        var page = await OpenListAsync();
        await ListSteps.Row(page, name).GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Delete") }).ClickAsync();
    }

    [When(@"^the user clicks delete on ""([^""]+)"" and cancels the dialog$")]
    public async Task ClickDeleteAndCancel(string name)
    {
        await ClickDelete(name);
        var dialog = (await driver.PageAsync()).GetByRole(AriaRole.Dialog);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Cancel"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [When(@"^the user changes the price of ""([^""]+)"" to ([\d.]+) and saves$")]
    public async Task ChangePrice(string name, string price)
    {
        var page = await OpenEditAsync(name);
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Res_Form_Price"), new() { Exact = true }), price);
        await SaveAsync(page);
    }

    /// <summary>Edits "Laser cutter": a new name and the invalid slot length.</summary>
    [When(@"^the user saves a resource with slot length (\d+)$")]
    public async Task SaveSlotLength(string minutes)
    {
        var page = await OpenEditAsync("Laser cutter");
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Res_Form_Name")), "Laser cutter XL");
        await SlotterDriver.FillAsync(SlotField(page), minutes);
        await SaveAsync(page);
    }

    [When(@"^the user assigns ""([^""]+)"" as required to ""([^""]+)"" and saves$")]
    public async Task AssignOption(string option, string name)
    {
        await driver.OptionAsync(option);
        var page = await OpenEditAsync(name);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_AddOption") }).ClickAsync();
        var select = page.GetByLabel(driver.Text("Res_Form_Option"), new() { Exact = true }).Last;
        await select.ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = option, Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = driver.Text("Res_Form_OptionRequired") }).Last.CheckAsync();
        await SaveSuccessfullyAsync(page);
    }

    /// <summary>
    /// "jdoe", a member of "Laser", has a booking of the resource tomorrow 15:00, 30 hours ahead: before the change the default
    /// deadline of 24 hours lets them cancel it, which the step checks first.
    /// </summary>
    [When(@"^the user clears the cancellation deadline of ""([^""]+)"" and saves$")]
    public async Task ClearDeadline(string name)
    {
        await EnsureCatalogAsync();
        await OwnerAsync();
        await driver.BookAsync(Owner, name, Tomorrow(15), Tomorrow(16));
        var booking = await OpenOwnBookingAsync();
        await Expect(booking.GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel") })).ToBeVisibleAsync();
        driver.Actor = null;
        var page = await OpenEditAsync(name);
        await OverrideAsync(page, "Res_Form_OverridesCancellation");
        var deadline = page.GetByLabel(driver.Text("Res_Form_CancellationDeadline"), new() { Exact = true });
        await Expect(deadline).Not.ToHaveValueAsync("");
        await deadline.ClearAsync();
        await deadline.BlurAsync();
        await Expect(deadline).ToHaveValueAsync("");
        await SaveSuccessfullyAsync(page);
    }

    private async Task<IPage> OpenOwnBookingAsync()
    {
        await driver.SignInAsync(Owner);
        return await driver.GotoAsync($"/bookings/{driver.LastBookingId}");
    }

    [Then(@"^only resources of ""([^""]+)"" are listed$")]
    public async Task OnlyGroup(string group)
    {
        var page = await driver.PageAsync();
        var expected = _values.Where(v => v.Value[0] == group).Select(v => v.Key).ToList();
        Assert.NotEmpty(expected);
        // Members take the group of their set.
        expected.AddRange(expected.Where(_members.ContainsKey).SelectMany(set => Enumerable.Range(1, _members[set]).Select(i => $"{set} {i}")).ToList());
        await Expect(ListSteps.DataRows(page)).ToHaveCountAsync(expected.Count);
        foreach (var name in expected)
        {
            await Expect(ListSteps.Row(page, name)).ToBeVisibleAsync();
        }
    }

    [Then(@"^the dialog states that (\d+) bookings will be deleted$")]
    public async Task DialogStatesBookings(int count) =>
        await Expect((await driver.PageAsync()).GetByRole(AriaRole.Dialog))
            .ToContainTextAsync(driver.Text("Res_Delete_ConfirmBookings", "Laser cutter", count));

    /// <summary>
    /// The list shows "Coffee machine" of the catalog, priced 1.50 in these scenarios. "No amount is converted" follows from the
    /// same number with the other currency.
    /// </summary>
    [Then(@"^1\.5 is shown as ""([^""]+)""(?: and no amount is converted)?$")]
    public async Task AmountShownAs(string text)
    {
        Assert.Equal(1.5m, _coffeePrice);
        // The price follows the amount with its unit, e.g. "1,50 € / Stunde".
        await Expect(Cell(await driver.PageAsync(), "Coffee machine", "Res_Col_Price")).ToContainTextAsync(text);
    }

    // --- Price with unit ---

    [Given(@"^((?:""[^""]+"" with price \d+\.\d\d(?: per (?:hour|day))?(?:, | and )?)+)$")]
    public async Task ResourcesWithPrices(string list)
    {
        foreach (Match item in Regex.Matches(list, @"""([^""]+)"" with price (\d+\.\d\d)( per (?:hour|day))?"))
        {
            var price = decimal.Parse(item.Groups[2].Value, CultureInfo.InvariantCulture);
            await driver.CreateResourceAsync(item.Groups[1].Value, configure: r => (r.Price, r.PriceUnit) = (price, Patterns.PriceUnit(item.Groups[3].Value)));
        }
    }

    [Given(@"^""([^""]+)"" has the price (\d+\.\d\d) per (hour|day)$")]
    public async Task HasPrice(string name, decimal price, string unit) =>
        await driver.CreateResourceAsync(name, configure: r => (r.Price, r.PriceUnit) = (price, Patterns.PriceUnit(unit)));

    [When(@"^the user enters the price (\d+\.\d\d) per (hour|day) for ""([^""]+)"" and saves$")]
    public async Task EntersPrice(string price, string unit, string name)
    {
        await driver.CreateResourceAsync(name);
        var page = await OpenEditAsync(name);
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Res_Form_Price"), new() { Exact = true }), price);
        await SelectUnitAsync(page, unit);
        await SaveSuccessfullyAsync(page);
    }

    [Then(@"^""([^""]+)"" has the price (\d+\.\d\d) per (hour|day)$")]
    public async Task HasSavedPrice(string name, decimal price, string unit)
    {
        await using var db = await driver.DbAsync();
        var resource = db.Resources.Single(r => r.Name == name);
        Assert.Equal((price, Patterns.PriceUnit(unit)), (resource.Price, resource.PriceUnit));
    }

    [When(@"^the user opens `/resources/new`$")]
    public async Task OpensNew()
    {
        await EnsureCatalogAsync();
        await driver.ActAsync();
        await driver.GotoAsync("/resources/new");
    }

    [Then(@"^the price shows (\d+\.\d\d) per (hour|day)$")]
    public async Task PriceShows(string price, string unit)
    {
        var page = await driver.PageAsync();
        var groupValue = page.GetByTestId("group-value").Filter(new() { HasText = driver.Text("Res_Form_Price") });
        var field = page.GetByLabel(driver.Text("Res_Form_Price"), new() { Exact = true });
        await Expect(field.Or(groupValue)).ToBeVisibleAsync();
        if (await groupValue.CountAsync() > 0)
        {
            // A new resource shows the price of its group as text, e.g. "Price: €1.00 / hour (from the group)".
            await Expect(groupValue).ToContainTextAsync(decimal.Parse(price, CultureInfo.InvariantCulture).ToString("N2", driver.Culture));
            return;
        }

        await Expect(field).ToHaveValueAsync(price);
        await Expect(page.GetByTestId("price-unit")).ToHaveValueAsync(driver.Text($"PriceUnit_{Patterns.PriceUnit(unit)}"));
    }

    private async Task SelectUnitAsync(IPage page, string unit)
    {
        await page.GetByTestId("price-unit").ClickAsync();
        await page.Locator(".mud-popover-open").GetByText(driver.Text($"PriceUnit_{Patterns.PriceUnit(unit)}"), new() { Exact = true }).ClickAsync();
    }

    [Then(@"^a success message is shown and the list shows ([\d.]+)$")]
    public async Task SavedAndListShows(string price)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/resources$"));
        await Expect(ListSteps.Row(page, driver.Subject!)).ToContainTextAsync(price);
    }

    [Then(@"^an error is shown at the slot length and the entered values remain$")]
    public async Task SlotLengthError()
    {
        var page = await driver.PageAsync();
        await Expect(SlotterDriver.FieldError(page, SlotField(page)))
            .ToHaveTextAsync(driver.Text("Res_Err_SlotLengthInvalid", DurationText(Resource.MinSlotMinutes), DurationText(Resource.MaxSlotMinutes)));
        await Expect(SlotField(page)).ToHaveValueAsync("25");
        await Expect(page.GetByLabel(driver.Text("Res_Form_Name"))).ToHaveValueAsync("Laser cutter XL");
    }

    [Then(@"^""([^""]+)"" uses ""([^""]+)"" as required option$")]
    public async Task UsesOption(string name, string option)
    {
        var page = await OpenEditAsync(name);
        await Expect(page.GetByLabel(driver.Text("Res_Form_Option"), new() { Exact = true })).ToHaveValueAsync(option);
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = driver.Text("Res_Form_OptionRequired") })).ToBeCheckedAsync();
    }

    [Then(@"^users can no longer cancel their own bookings of ""([^""]+)""$")]
    public async Task NoSelfCancel(string name)
    {
        var page = await OpenOwnBookingAsync();
        await Expect(page.GetByText(name).First).ToBeVisibleAsync();
        await Expect(page.GetByText(driver.Text("Booking_NoSelfCancel"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel") })).ToHaveCountAsync(0);
    }

    [Then(@"^""([^""]+)"" exists with the option ""([^""]+)"" and the access role ""([^""]+)"", and ""([^""]+)"" is unchanged$")]
    public async Task CopyExists(string copy, string option, string role, string original)
    {
        foreach (var name in new[] { copy, original })
        {
            var page = await driver.GotoAsync("/resources");
            await Expect(ListSteps.Row(page, name)).ToContainTextAsync(role);
            await ListSteps.Row(page, name).GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync();
            await Expect(page).ToHaveURLAsync(new Regex(@"/resources/\d+$"));
            await Expect(page.GetByLabel(driver.Text("Res_Form_Name"))).ToHaveValueAsync(name);
            await Expect(page.GetByLabel(driver.Text("Res_Form_Option"), new() { Exact = true })).ToHaveValueAsync(option);
        }
    }

    /// <summary>Creates the catalog unless a step arranged resources.</summary>
    public async Task EnsureCatalogAsync()
    {
        if (driver.ResourceNames.Count == 0)
        {
            await Resources(Catalog.Trim());
        }
    }

    /// <summary>Checks the cells of the arranged resources against their arranged values.</summary>
    public async Task ExpectArrangedValuesAsync(IPage page, IEnumerable<string> names)
    {
        foreach (var name in names.Where(_values.ContainsKey))
        {
            for (var i = 0; i < Columns.Length; i++)
            {
                var cell = Cell(page, name, Columns[i]);
                if (Columns[i] == "Res_Col_Price")
                {
                    await Expect(cell).ToContainTextAsync(_values[name][i]);
                }
                else
                {
                    await Expect(cell).ToHaveTextAsync(_values[name][i]);
                }
            }
        }
    }

    /// <summary>
    /// Values: group "X" (default <see cref="SlotterDriver.DefaultGroup"/>), price (5.00), instances (4), opening hours ("Lab", the only ones), role "X" or all. Values left
    /// out get the defaults of <see cref="SlotterDriver.CreateResourceAsync"/>: 5.00, 1 instance, "Lab", all users.
    /// </summary>
    private async Task CreateAsync(string name, IReadOnlyList<string> values)
    {
        var groupId = await driver.GroupAsync();
        var price = name == "Coffee machine" && _coffeePrice is { } coffee ? coffee : 5m;
        var instances = 1;
        string? role = null;
        var group = SlotterDriver.DefaultGroup;
        foreach (var value in values)
        {
            if (Regex.Match(value, @"^group ""([^""]+)""$") is { Success: true } groupMatch)
            {
                group = groupMatch.Groups[1].Value;
                groupId = await driver.GroupAsync(group);
            }
            else if (Regex.Match(value, @"^role ""([^""]+)""$") is { Success: true } roleMatch)
            {
                role = roleMatch.Groups[1].Value;
                await driver.RoleAsync(role);
            }
            else if (value.Contains('.'))
            {
                price = decimal.Parse(value, CultureInfo.InvariantCulture);
            }
            else if (int.TryParse(value, out var count))
            {
                instances = count;
            }
            else if (Regex.Match(value, @"^(\d+) members$") is { Success: true } membersMatch)
            {
                instances = int.Parse(membersMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                _members[name] = instances;
            }
            else if (value is not ("all" or "\"Lab\""))
            {
                throw new ArgumentException($"Unknown resource value {value}.");
            }
        }

        await driver.CreateResourceAsync(name, accessRoles: role is null ? null : [role], configure: r =>
        {
            r.GroupId = groupId;
            r.Price = price;
            r.Instances = instances;
        });
        // Price: "5.00" in "€5.00"; the currency format itself is checked by the currency scenarios.
        _values[name] = [group, price.ToString("N2", driver.Culture), instances.ToString(), "Lab", role ?? driver.Text("Res_Access_All")];
        driver.Subject ??= name;
    }

    /// <summary>The cell of <paramref name="name"/>'s row in the column titled <paramref name="column"/> (resx key).</summary>
    private ILocator Cell(IPage page, string name, string column) =>
        ListSteps.Row(page, name).Locator($"td[data-label='{driver.Text(column)}']");

    private DateTime Tomorrow(int hour) => driver.Server.Today.AddDays(1).AddHours(hour);

    private async Task OwnerAsync()
    {
        if (!driver.HasUser(Owner))
        {
            var actor = driver.Actor;
            await driver.CreateUserAsync(Owner, [Permissions.BookResources]);
            await driver.AddToRoleAsync(Owner, "Laser");
            driver.Actor = actor;
        }
    }

    private ILocator SlotField(IPage page) => page.GetByLabel(driver.Text("Res_Form_SlotMinutes"), new() { Exact = true });

    private async Task<IPage> OpenListAsync()
    {
        await EnsureCatalogAsync();
        await driver.ActAsync();
        return await driver.GotoAsync("/resources");
    }

    private async Task<IPage> OpenEditAsync(string name)
    {
        await EnsureCatalogAsync();
        driver.Subject = name;
        await driver.ActAsync();

        var page = await driver.GotoAsync($"/resources/{driver.Resource(name)}");
        // The form renders the resource after loading it; input before that is overwritten.
        await Expect(page.GetByLabel(driver.Text("Res_Form_Name"))).ToHaveValueAsync(name);
        return page;
    }

    private async Task SaveAsync(IPage page) =>
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();

    /// <summary>Saves and waits until the app saved and returned to the list.</summary>
    private async Task SaveSuccessfullyAsync(IPage page)
    {
        await SaveAsync(page);
        await Expect(page.GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/resources$"));
    }
}
