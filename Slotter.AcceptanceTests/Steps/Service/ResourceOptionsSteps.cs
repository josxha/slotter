using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Configuration;
using Slotter.EventLog;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>Resource options through <see cref="ResourceOptionService"/>; see <see cref="CatalogSteps"/> for the defaults.</summary>
[Binding]
[Scope(Feature = "resource-options")]
public sealed class ResourceOptionsSteps(SlotterDriver driver, CatalogSteps catalog)
{
    private List<BookingIssue>? _issues;
    private string? _user;
    private List<ResourceOptionSummary>? _list;
    private Microsoft.Playwright.IPage? _page;
    private int? _booking;

    private static ResourceOptionValue Value(string name, decimal price = 0m, PriceMode mode = PriceMode.Adds) =>
        new() { Name = name, Price = price, PriceMode = mode };

    private async Task<ResourceResult> SaveAsync(ResourceOption option)
    {
        var actor = await catalog.ActorAsync();
        return catalog.Result = await driver.WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(actor, option));
    }

    private async Task<ResourceOptionSummary?> FindAsync(string name) =>
        (await driver.WithAsync<ResourceOptionService, List<ResourceOptionSummary>>(s => s.GetAllAsync())).SingleOrDefault(o => o.Name == name);

    private async Task<ResourceOption> LoadAsync(string name)
    {
        var id = (await FindAsync(name))!.Id;
        return (await driver.WithAsync<ResourceOptionService, ResourceOption?>(s => s.GetAsync(id)))!;
    }

    private async Task<int> ValueIdAsync(string option, string value)
    {
        await using var db = await driver.DbAsync();
        return await db.ResourceOptionValues.Where(v => v.Name == value && db.ResourceOptions.Any(o => o.Id == v.OptionId && o.Name == option))
            .Select(v => v.Id).SingleAsync();
    }

    private async Task CheckAsync(string userName, string value)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        var id = driver.User(userName).Id;
        var valueId = await ValueIdAsync("Material", value);
        _issues = await driver.WithAsync<ResourceService, List<BookingIssue>?>(s =>
            s.CheckBookingAsync(id, id, driver.Resource("Prusa MK4"), driver.Day(0, 13), driver.Day(0, 14), [valueId]));
        Assert.NotNull(_issues);
    }

    private async Task PrinterWithAsync(params ResourceOptionValue[] values)
    {
        var option = await driver.OptionAsync("Material", values);
        await driver.CreateResourceAsync("Prusa MK4", configure: r => r.Options = [new ResourceOptionAssignment { OptionId = option }]);
    }

    // --- Option data ---

    [When(@"^an authorized user saves the option ""([^""]+)"" with values ""([^""]+)"" and ""([^""]+)""$")]
    public async Task SavesOption(string name, string first, string second) =>
        await SaveAsync(new ResourceOption { Name = name, Values = [Value(first), Value(second)] });

    [Then(@"^the option ""([^""]+)"" exists with both values$")]
    public async Task ExistsWithBoth(string name)
    {
        catalog.ExpectSaved();
        Assert.Equal(["PLA", "rPLA"], (await FindAsync(name))!.Values.Select(v => v.Name).Order(StringComparer.Ordinal));
    }

    [When(@"^an option is saved without a value$")]
    public async Task SavedWithoutValue() => await SaveAsync(new ResourceOption { Name = "Material" });

    [Then(@"^the save is rejected with a message at the values$")]
    public void RejectedAtValues() => catalog.ExpectRejected(ResourceIssueCodes.ValuesMissing, ResourceFields.Values);

    [When(@"^""([^""]+)"" is saved with values ""([^""]+)"" and ""([^""]+)""$")]
    public async Task SavedWithValues(string name, string first, string second) =>
        await SaveAsync(new ResourceOption { Name = name, Values = [Value(first), Value(second)] });

    [Then(@"^the save is rejected with the message that the value name is used twice$")]
    public void ValueTwice() => catalog.ExpectRejected(ResourceIssueCodes.ValueNameDuplicate, ResourceFields.Value(1), "pla");

    [When(@"^a value ""([^""]+)"" with mode ""adds"" and price per hour (-?\d+\.\d\d) is saved$")]
    public async Task SavesDiscount(string name, decimal price) =>
        await SaveAsync(new ResourceOption { Name = "Material", Values = [Value("PLA", 0.5m), Value(name, price)] });

    [Then(@"^the value is saved with (-?\d+\.\d\d)$")]
    public async Task SavedWith(decimal price)
    {
        catalog.ExpectSaved();
        Assert.Equal(price, (await FindAsync("Material"))!.Values.Single(v => v.Name == "Member").Price);
    }

    [When(@"^a value ""([^""]+)"" with mode ""(adds|replaces)"" and price per day (\d+\.\d\d) is saved$")]
    public async Task SavesDayPrice(string name, string mode, decimal price) =>
        await SaveAsync(new ResourceOption
        {
            Name = "Booking type",
            Values = [new ResourceOptionValue { Name = name, Price = price, PriceUnit = PriceUnit.Day, PriceMode = Mode(mode) }],
        });

    [Then(@"^the value is saved with (\d+\.\d\d) per (hour|day)$")]
    public async Task SavedWithUnit(decimal price, string unit)
    {
        catalog.ExpectSaved();
        var value = Assert.Single((await FindAsync("Booking type"))!.Values);
        Assert.Equal((price, Patterns.PriceUnit(unit)), (value.Price, value.PriceUnit));
    }

    [Given(@"^the option ""([^""]+)"" with the value ""([^""]+)"" (\d+\.\d\d) per (hour|day) \((adds|replaces)\)$")]
    public async Task OptionWithPrice(string option, string value, decimal price, string unit, string mode) =>
        await driver.OptionAsync(option, new ResourceOptionValue { Name = value, Price = price, PriceUnit = Patterns.PriceUnit(unit), PriceMode = Mode(mode) });

    [When(@"^an authorized user opens `/resource-options`$")]
    public async Task OpensList() => _list = await driver.WithAsync<ResourceOptionService, List<ResourceOptionSummary>>(s => s.GetAllAsync());

    [Then(@"^""([^""]+)"" is shown with ""([^""]+)""$")]
    public void ShownWith(string value, string price)
    {
        var shown = _list!.SelectMany(o => o.Values).Single(v => v.Name == value);
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en");
        try
        {
            Assert.Equal(price, $"{CurrencyFormat.Format(shown.Price, "EUR")} {SlotterDriver.TextIn("en", $"PriceUnit_{shown.PriceUnit}_Suffix")}");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    private static PriceMode Mode(string mode) => mode == "adds" ? PriceMode.Adds : PriceMode.Replaces;

    [When(@"^a value with mode ""replaces"" is saved with price per hour (-?\d+)$")]
    public async Task SavesNegative(decimal price) =>
        await SaveAsync(new ResourceOption { Name = "Service level", Values = [Value("Express", price, PriceMode.Replaces)] });

    [Then(@"^the save is rejected with a message at the price$")]
    public async Task RejectedAtPrice()
    {
        catalog.ExpectRejected(ResourceIssueCodes.ValuePriceInvalid, ResourceFields.Value(0));
        Assert.Null(await FindAsync("Service level"));
    }

    [Given(@"^the value ""([^""]+)"" of ""Material"" is restricted to role ""([^""]+)""$")]
    public async Task Restricted(string value, string role)
    {
        var roleId = await driver.CreateRoleAsync(role, []);
        await PrinterWithAsync(Value("PLA", 0.5m), new ResourceOptionValue
        {
            Name = value, Price = 3m, UsableByAll = false, Roles = [new ResourceOptionValueRole { RoleId = roleId }],
        });
    }

    [When(@"^usage is checked for a user without ""([^""]+)""$")]
    public async Task CheckedWithout(string role) => await CheckAsync(_user = "jdoe", "Resin");

    [Then(@"^the result is ""no permission for this option value""$")]
    public void NoPermission() =>
        Assert.Contains(_issues!, i => i.Violation == BookingViolation.OptionValueNoPermission && i.Subject == "Resin");

    [Given(@"^the value ""([^""]+)"" is usable by all$")]
    public async Task UsableByAll(string value) => await PrinterWithAsync(Value(value, 0.5m));

    [When(@"^usage is checked for a user with access to the resource$")]
    public async Task CheckedWithAccess() => await CheckAsync(_user = "jdoe", "PLA");

    [Then(@"^the user may use ""([^""]+)""$")]
    public void MayUse(string value) => Assert.Empty(_issues!);

    [When(@"^""([^""]+)"" and ""([^""]+)"" are both saved with option ""([^""]+)""$")]
    public async Task BothSaved(string first, string second, string option)
    {
        var id = await driver.OptionAsync(option, Value("PLA", 0.5m), Value("PETG", 1m));
        foreach (var name in new[] { first, second })
        {
            var resource = await catalog.NewResourceAsync(name);
            resource.Options = [new ResourceOptionAssignment { OptionId = id }];
            catalog.ExpectSaved(await catalog.SaveResourceAsync(resource));
        }
    }

    [Then(@"^both offer the values of ""([^""]+)"" with the same prices$")]
    public async Task BothOffer(string option)
    {
        static List<(string, decimal, PriceMode)> Prices(Resource r) =>
            [.. r.Options.Single().Option!.Values.Select(v => (v.Name, v.Price, v.PriceMode)).Order()];

        var first = await catalog.LoadResourceAsync("Prusa MK4");
        var second = await catalog.LoadResourceAsync("Bambu X1");
        Assert.Equal(option, first.Options.Single().Option!.Name);
        Assert.Equal([("PETG", 1m, PriceMode.Adds), ("PLA", 0.5m, PriceMode.Adds)], Prices(first));
        Assert.Equal(Prices(first), Prices(second));
    }

    [When(@"^a resource is saved with ""([^""]+)"" assigned twice$")]
    public async Task AssignedTwice(string option)
    {
        var id = await driver.OptionAsync(option);
        var resource = await catalog.NewResourceAsync("Prusa MK4");
        resource.Options = [new ResourceOptionAssignment { OptionId = id }, new ResourceOptionAssignment { OptionId = id }];
        await catalog.SaveResourceAsync(resource);
    }

    [Then(@"^the save is rejected with the message that the option is used twice$")]
    public void OptionTwice() => catalog.ExpectRejected(ResourceIssueCodes.OptionDuplicate);

    [Given(@"^options ""([^""]+)"" and ""([^""]+)"" each contain a replacing value$")]
    public async Task TwoReplacing(string first, string second)
    {
        await driver.OptionAsync(first, Value("PLA", 4m, PriceMode.Replaces));
        await driver.OptionAsync(second, Value("Express", 9m, PriceMode.Replaces));
    }

    [When(@"^a resource is saved with both$")]
    public async Task SavedWithBoth()
    {
        var resource = await catalog.NewResourceAsync("Prusa MK4");
        resource.Options = [new ResourceOptionAssignment { OptionId = await driver.OptionAsync("Material") },
            new ResourceOptionAssignment { OptionId = await driver.OptionAsync("Service level") }];
        await catalog.SaveResourceAsync(resource);
    }

    [Then(@"^the save is rejected with a message at the options$")]
    public void RejectedAtOptions() => catalog.ExpectRejected(ResourceIssueCodes.ReplacingOptionsConflict, ResourceFields.Options);

    [Given(@"^""([^""]+)"" uses ""([^""]+)""$")]
    public async Task Uses(string resource, string option)
    {
        var id = await driver.OptionAsync(option);
        await driver.CreateResourceAsync(resource, configure: r => r.Options = [new ResourceOptionAssignment { OptionId = id }]);
    }

    [When(@"^the user deletes ""([^""]+)""$")]
    public async Task Deletes(string option)
    {
        var actor = await catalog.ActorAsync();
        var id = (await FindAsync(option))!.Id;
        catalog.Result = await driver.WithAsync<ResourceOptionService, ResourceResult>(s => s.DeleteAsync(actor, id));
    }

    [Then(@"^the deletion is rejected with the message that ""([^""]+)"" uses it$")]
    public async Task InUse(string resource)
    {
        catalog.ExpectRejected(ResourceIssueCodes.OptionInUse, arg: resource);
        Assert.NotNull(await FindAsync("Material"));
    }

    [When(@"^a user adds the value ""([^""]+)"" to ""([^""]+)""$")]
    public async Task AddsValue(string value, string option)
    {
        await driver.OptionAsync(option, Value("PLA", 0.5m));
        var loaded = await LoadAsync(option);
        loaded.Values.Add(Value(value, 1m));
        catalog.ExpectSaved(await SaveAsync(loaded));
    }

    [Then(@"^the event log contains an entry naming the user and ""([^""]+)""$")]
    public Task Logged(string option) => catalog.ExpectLoggedAsync(EventTypes.Resources.OptionChanged, option);

    [When(@"^the user restricts ""([^""]+)"" to role ""([^""]+)"" and saves$")]
    public async Task RestrictsAndSaves(string value, string role)
    {
        var roleId = await driver.CreateRoleAsync(role, []);
        await driver.OptionAsync("Material", Value("PLA", 0.5m), Value(value, 3m));
        var loaded = await LoadAsync("Material");
        var resin = loaded.Values.Single(v => v.Name == value);
        resin.UsableByAll = false;
        resin.Roles = [new ResourceOptionValueRole { RoleId = roleId }];
        await SaveAsync(loaded);
    }

    [Then(@"^a success message is shown and the list shows ""([^""]+)"" as restricted$")]
    public async Task ShownRestricted(string value)
    {
        catalog.ExpectSaved();
        var summary = (await FindAsync("Material"))!.Values.Single(v => v.Name == value);
        Assert.False(summary.UsableByAll);
        Assert.Equal(["Resin trained"], summary.Roles);
        Assert.True((await FindAsync("Material"))!.Values.Single(v => v.Name == "PLA").UsableByAll);
    }

    [Given(@"^an option ""([^""]+)"" with the values ""([^""]+)"" and ""([^""]+)""$")]
    public async Task OptionWith(string name, string first, string second) => await driver.OptionAsync(name, Value(first, 1m), Value(second, 2m));

    [When(@"^the user chooses ""copy"", renames it to ""([^""]+)"" and saves$")]
    public async Task Copies(string name) => await SaveAsync((await LoadAsync("Material")).CopyAsNew(name));

    [Then(@"^""([^""]+)"" exists with the values ""([^""]+)"" and ""([^""]+)"", and ""([^""]+)"" is unchanged$")]
    public async Task CopyExists(string copy, string first, string second, string original)
    {
        catalog.ExpectSaved();
        var copied = (await FindAsync(copy))!;
        var source = (await FindAsync(original))!;
        Assert.NotEqual(source.Id, copied.Id);
        Assert.Equal([(first, 1m), (second, 2m)], copied.Values.Select(v => (v.Name, v.Price)).Order());
        Assert.Equal(copied.Values.Select(v => (v.Name, v.Price)).Order(), source.Values.Select(v => (v.Name, v.Price)).Order());
        await using var db = await driver.DbAsync();
        Assert.Equal(2, await db.ResourceOptionValues.CountAsync(v => v.OptionId == source.Id));
    }

    // --- Booking rules of option values ---

    private static readonly Dictionary<string, EndRule> EndRules = new()
    {
        ["end in a later opening window"] = EndRule.EndInLaterOpening,
    };

    private void ExpectRejectedAt(string field)
    {
        Assert.False(catalog.Result!.Succeeded, "The save succeeded.");
        Assert.Contains(catalog.Result.Errors, e => e.Field == field);
    }

    [When(@"^an authorized user saves the option ""([^""]+)"" with the value ""([^""]+)"" and the value ""([^""]+)"" with slot length 1 day and end rule ""([^""]+)""$")]
    public async Task SavesLending(string name, string plain, string lending, string rule)
    {
        var value = Value(lending);
        value.SlotMinutes = 1440;
        value.EndRule = EndRules[rule];
        await SaveAsync(new ResourceOption { Name = name, Values = [Value(plain), value] });
    }

    [Then(@"^""([^""]+)"" has slot length (\d+) minutes and end rule ""([^""]+)""$")]
    public async Task HasRules(string value, int slot, string rule)
    {
        catalog.ExpectSaved();
        var saved = (await FindAsync("Booking type"))!.Values.Single(v => v.Name == value);
        Assert.Equal(slot, saved.SlotMinutes);
        Assert.Equal(EndRules[rule], saved.EndRule);
        Assert.Null(saved.MinDurationMinutes);
    }

    [Then(@"^""([^""]+)"" has no booking rules$")]
    public async Task NoRules(string value)
    {
        var saved = (await FindAsync("Booking type"))!.Values.Single(v => v.Name == value);
        Assert.Null(saved.SlotMinutes);
        Assert.Null(saved.MinDurationMinutes);
        Assert.Null(saved.EndRule);
    }

    [When(@"^an option is saved with a value with slot length (\d+) minutes$")]
    public async Task SavedWithSlot(int minutes)
    {
        var value = Value("Lending");
        value.SlotMinutes = minutes;
        await SaveAsync(new ResourceOption { Name = "Booking type", Values = [value] });
    }

    [Then(@"^the save is rejected with a message at the slot length of the value$")]
    public void RejectedAtSlot() => ExpectRejectedAt(ResourceFields.ValueSlot(0));

    [When(@"^an option is saved with a value with slot length 1 day and minimum duration (\d+) hours$")]
    public async Task SavedWithMinimum(int hours)
    {
        var value = Value("Lending");
        value.SlotMinutes = 1440;
        value.MinDurationMinutes = hours * 60;
        await SaveAsync(new ResourceOption { Name = "Booking type", Values = [value] });
    }

    [Then(@"^the save is rejected with a message at the minimum duration of the value$")]
    public void RejectedAtMinimum() => ExpectRejectedAt(ResourceFields.ValueMinDuration(0));

    [Given(@"^the option ""([^""]+)"" with the value ""([^""]+)"" with slot length 1 day$")]
    public async Task OptionWithLending(string name, string value)
    {
        var lending = Value(value);
        lending.SlotMinutes = 1440;
        await driver.OptionAsync(name, lending);
    }

    [Then(@"^""([^""]+)"" is shown with the slot length ""(\d+) (minute|hour|day)s?""$")]
    public void ShownWithSlot(string value, int count, string unit)
    {
        var shown = _list!.SelectMany(o => o.Values).Single(v => v.Name == value);
        Assert.Equal(count * unit switch { "day" => 1440, "hour" => 60, _ => 1 }, shown.SlotMinutes);
    }

    // --- Order of option values ---

    private List<string>? _offered;

    [Given(@"^the option ""([^""]+)"" with the values(?: in the order)? ((?:""[^""]+""(?:, | and )?)+)$")]
    public async Task OptionWithOrderedValues(string name, string values) =>
        await driver.OptionAsync(name, [.. Names(values).Select(n => Value(n))]);

    [When(@"^an authorized user moves ""([^""]+)"" to the first position and saves$")]
    public async Task MoveFirst(string value)
    {
        var option = await LoadAsync("Material");
        var moved = option.Values.Single(v => v.Name == value);
        option.Values = [moved, .. option.Values.Where(v => v != moved)];
        await SaveAsync(option);
    }

    [Then(@"^the values of ""([^""]+)"" are in the order ((?:""[^""]+""(?:, )?)+)$")]
    public async Task ValuesInOrder(string option, string order)
    {
        catalog.ExpectSaved();
        Assert.Equal(Names(order), (await LoadAsync(option)).Values.Select(v => v.Name));
    }

    [Given(@"^""([^""]+)"" uses the option ""([^""]+)""$")]
    public async Task UsesOption(string resource, string option)
    {
        var id = await driver.OptionAsync(option);
        await driver.CreateResourceAsync(resource, configure: r => r.Options = [new ResourceOptionAssignment { OptionId = id }]);
    }

    /// <summary>The values the booking form offers come from the resource as <see cref="ResourceService"/> loads it.</summary>
    [When(@"^""([^""]+)"" chooses the value of ""([^""]+)"" when booking ""([^""]+)""$")]
    public async Task ChoosesValue(string _, string option, string resource)
    {
        var loaded = await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(resource)));
        _offered = loaded!.Options.Single(a => a.Option!.Name == option).Option!.Values.Select(v => v.Name).ToList();
    }

    [Then(@"^the values are offered in the order ((?:""[^""]+""(?:, )?)+)$")]
    public void OfferedInOrder(string order) => Assert.Equal(Names(order), _offered);

    // --- Display names ---

    private async Task<int> OptionWithDisplayNameAsync(string name, string? displayName)
    {
        if (driver.Option(name) is { } existing)
        {
            return existing;
        }

        var id = await driver.OptionAsync(name, Value("PLA"), Value("PETG"));
        if (displayName is not null)
        {
            var option = await LoadAsync(name);
            option.DisplayName = displayName;
            Assert.True((await SaveAsync(option)).Succeeded);
        }

        return id;
    }

    [Given(@"^(?:the|an) option ""([^""]+)"" without display name$")]
    public async Task OptionWithoutDisplayName(string name) => await OptionWithDisplayNameAsync(name, null);

    [Given(@"^(?:the|an) option ""([^""]+)"" with the display name ""([^""]+)""$")]
    public async Task OptionWithDisplayName(string name, string displayName) => await OptionWithDisplayNameAsync(name, displayName);

    [Given(@"^the options ""([^""]+)"" and ""([^""]+)"" with the display name ""([^""]+)""$")]
    public async Task TwoOptions(string first, string second, string displayName)
    {
        await OptionWithDisplayNameAsync(first, null);
        await OptionWithDisplayNameAsync(second, displayName);
    }

    [When(@"^an authorized user saves the option ""([^""]+)"" with the display name ""([^""]+)""$")]
    public async Task SavesWithDisplayName(string name, string displayName) =>
        await SaveAsync(new ResourceOption { Name = name, DisplayName = displayName, Values = [Value("PLA")] });

    [Then(@"^the option ""([^""]+)"" exists with the display name ""([^""]+)""$")]
    public async Task ExistsWithDisplayName(string name, string displayName)
    {
        catalog.ExpectSaved();
        Assert.Equal(displayName, (await LoadAsync(name)).DisplayName);
    }

    [Then(@"^""([^""]+)"" is listed with the display name ""([^""]+)""$")]
    public void ListedWithDisplayName(string name, string displayName) =>
        Assert.Equal(displayName, _list!.Single(o => o.Name == name).DisplayName);

    [When(@"^the user chooses ""copy"" and saves$")]
    public async Task CopiesUnchanged() => await SaveAsync((await LoadAsync("Material")).CopyAsNew("Material (copy)"));

    [Then(@"^""([^""]+)"" exists with the display name ""([^""]+)""$")]
    public async Task CopyHasDisplayName(string name, string displayName) => await ExistsWithDisplayName(name, displayName);

    [Given(@"^""([^""]+)"" uses the option ""([^""]+)"" without display name$")]
    public Task UsesOptionWithoutDisplayName(string resource, string option) => UsesOptionWithDisplayName(resource, option, null);

    [Given(@"^""([^""]+)"" uses the option ""([^""]+)"" with the display name ""([^""]+)""$")]
    public async Task UsesOptionWithDisplayName(string resource, string option, string? displayName)
    {
        var id = await OptionWithDisplayNameAsync(option, string.IsNullOrEmpty(displayName) ? null : displayName);
        await driver.CreateResourceAsync(resource, configure: r => r.Options = [new ResourceOptionAssignment { OptionId = id }]);
    }

    /// <summary>The step names the booking page, so it opens it in the browser for tomorrow 13:00–14:00.</summary>
    [When(@"^""(\w+)"" selects ""([^""]+)"" on the booking page$")]
    public async Task SelectsOnBookingPage(string userName, string resource)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.SignInAsync(userName);
        _page = await driver.GotoAsync($"/book?resource={driver.Resource(resource)}&start={driver.Day(1, 13):yyyy-MM-ddTHH:mm}&end={driver.Day(1, 14):yyyy-MM-ddTHH:mm}");
    }

    [Then(@"^the option is shown as ""([^""]+)""$")]
    public async Task OptionShownAs(string name) =>
        await Microsoft.Playwright.Assertions.Expect(_page!.Locator(".mud-select label")
            .Filter(new() { HasTextRegex = new System.Text.RegularExpressions.Regex($"^\\s*{System.Text.RegularExpressions.Regex.Escape(name)}\\s*\\*?\\s*$") }))
            .ToBeVisibleAsync();

    [Given(@"^a booking of ""([^""]+)"" with ""([^""]+)"" = ""([^""]+)"", where the option ""([^""]+)"" had the display name ""([^""]+)""$")]
    public async Task BookingWithShownName(string resource, string _, string value, string option, string displayName)
    {
        await UsesOptionWithDisplayName(resource, option, displayName);
        await driver.EnsureUserAsync("jdoe", Permissions.BookResources);
        _booking = await driver.BookAsync("jdoe", resource, driver.Day(1, 13), driver.Day(1, 14), valueIds: [await ValueIdAsync(option, value)]);
    }

    [When(@"^the display name is changed to ""([^""]+)""$")]
    public async Task DisplayNameChanged(string displayName)
    {
        var option = await LoadAsync("Material (no TPU)");
        option.DisplayName = displayName;
        Assert.True((await SaveAsync(option)).Succeeded);
    }

    [Then(@"^the booking details still show ""([^""]+): ([^""]+)""$")]
    public async Task DetailsStillShow(string option, string value)
    {
        var admin = await driver.AdministratorAsync();
        var details = await driver.WithAsync<Slotter.Bookings.BookingService, Slotter.Bookings.BookingDetails?>(s => s.GetAsync(admin, _booking!.Value));
        var stored = Assert.Single(details!.Booking.Values);
        Assert.Equal((option, value), (stored.OptionName, stored.ValueName));
    }

    [When(@"^a resource is saved with both options$")]
    public async Task SavedWithBothOptions()
    {
        var resource = await catalog.NewResourceAsync("Prusa MK4");
        resource.Options = [.. new[] { "Material", "Material (no TPU)" }.Select(o => new ResourceOptionAssignment { OptionId = driver.Option(o)!.Value })];
        await catalog.SaveResourceAsync(resource);
    }

    [Then(@"^the save is rejected with the message that two options are shown as ""([^""]+)""$")]
    public void TwoShownAs(string name) => catalog.ExpectRejected(ResourceIssueCodes.OptionShownNameDuplicate, ResourceFields.Options, name);

    private static List<string> Names(string quoted) =>
        System.Text.RegularExpressions.Regex.Matches(quoted, @"""([^""]+)""").Select(m => m.Groups[1].Value).ToList();
}
