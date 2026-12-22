using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Components;
using Slotter.EventLog;
using Slotter.Materials;
using Slotter.Resources;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Materials, sales and stocktaking through their services. "assistant" holds "Sell materials" (<see cref="MaterialData"/>), "it" is the
/// last change, "the sale" the last recorded sale or internal use. Messages are compared with the English texts.
/// </summary>
[Binding]
[Scope(Feature = "materials")]
[Scope(Feature = "material-sales")]
[Scope(Feature = "stocktaking")]
public sealed class MaterialShopSteps(SlotterDriver driver, MaterialData data)
{
    private const string Number = @"(\d+(?:\.\d+)?)";
    private const string Items = @"((?:[\d.]+ of ""[^""]+""(?:, | and )?)+)";
    private const string User = @"""(\w+)""";

    private MaterialResult? _result;
    private List<string>? _listed;
    private int? _sale;
    private int? _stocktaking;

    private IStringLocalizer Localizer => driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>();

    private static IEnumerable<(string, decimal)> Parse(string items) =>
        Regex.Matches(items, @"(\d+(?:\.\d+)?) of ""([^""]+)""").Select(m => (m.Groups[2].Value, MaterialData.Number(m.Groups[1].Value)));

    private void ExpectRejected(string? message = null)
    {
        Assert.False(_result!.Succeeded, "The change succeeded.");
        if (message is null)
        {
            Assert.Equal(MaterialProblemCode.NotAllowed, Assert.Single(_result.Problems).Code);
            return;
        }

        var texts = _result.Problems.Select(p => ServiceSteps.InEnglish(() => MaterialText.Problem(p, Localizer))).ToList();
        Assert.Contains(texts, t => t.Contains(message, StringComparison.OrdinalIgnoreCase));
    }

    private void ExpectSucceeded() => Assert.True(_result!.Succeeded, string.Join(", ", _result.Problems.Select(p => p.Code)));

    // --- Users and materials ---

    [Given("^" + User + @" holds every permission but not ""([^""]+)""$")]
    public Task EveryPermissionBut(string userName, string permission) =>
        driver.CreateUserAsync(userName, Permissions.All.Except([SlotterDriver.Permission(permission)]).ToList(), act: false);

    [Given(@"^the material ""([^""]+)"" with " + Number + " sheets? at " + Number + "$")]
    public Task Arrange(string name, string stock, string price) => data.CreateAsync(name, MaterialData.Number(stock), MaterialData.Number(price));

    [Given(@"^the material ""([^""]+)"" is not offered$")]
    public Task NotOffered(string name) => data.CreateAsync(name, 5, offered: false);

    [When(@"^an administrator creates the material ""([^""]+)"" with " + Number + " sheets at " + Number + "$")]
    public async Task Create(string name, string stock, string price) => _result = await data.SaveAsync(new Material
    {
        Name = name, Type = "Glass", Unit = MaterialUnit.Sheet, Stock = MaterialData.Number(stock), Price = MaterialData.Number(price),
    });

    [When("^" + User + @" creates the material ""([^""]+)""$")]
    public async Task UserCreates(string userName, string name) =>
        _result = await data.SaveAsync(new Material { Name = name, Type = "Glass" }, await data.UserAsync(userName));

    [When(@"^an administrator changes the price of ""([^""]+)"" to " + Number + "$")]
    public async Task ChangePrice(string name, string price)
    {
        var material = (await data.FindAsync(name))!;
        material.Price = MaterialData.Number(price);
        _result = await data.SaveAsync(material);
        ExpectSucceeded();
    }

    [When(@"^an administrator records a delivery of " + Number + @" of ""([^""]+)""$")]
    public async Task Deliver(string quantity, string name)
    {
        var admin = await driver.AdministratorAsync();
        _result = await driver.WithAsync<MaterialService, MaterialResult>(s => s.DeliverAsync(admin, data.Id(name), MaterialData.Number(quantity), null));
        ExpectSucceeded();
    }

    [When("^" + User + " writes off " + Number + @" of ""([^""]+)"" with reason ""([^""]+)""$")]
    public async Task WriteOff(string userName, string quantity, string name, string? reason)
    {
        var actor = await data.UserAsync(userName);
        _result = await driver.WithAsync<MaterialService, MaterialResult>(s => s.WriteOffAsync(actor, data.Id(name), MaterialData.Number(quantity), reason));
    }

    [When("^" + User + " writes off " + Number + @" of ""([^""]+)"" without a reason$")]
    public Task WriteOffWithoutReason(string userName, string quantity, string name) => WriteOff(userName, quantity, name, null);

    [When(@"^an administrator deletes the material ""([^""]+)""$")]
    public async Task Delete(string name)
    {
        var admin = await driver.AdministratorAsync();
        _result = await driver.WithAsync<MaterialService, MaterialResult>(s => s.DeleteAsync(admin, data.Id(name)));
    }

    [When("^" + User + ", who holds no permission, lists the materials$")]
    public async Task Lists(string userName)
    {
        var actor = await data.UserAsync(userName);
        _listed = (await driver.WithAsync<MaterialService, List<Material>>(s => s.GetAllAsync(actor))).Select(m => m.Name).ToList();
    }

    [Then(@"^the list contains only ""([^""]+)""$")]
    public void ListContains(string name) => Assert.Equal([name], _listed);

    [Then(@"^the change is rejected and the material does not exist$")]
    public async Task RejectedNoMaterial()
    {
        ExpectRejected();
        await using var db = await driver.DbAsync();
        Assert.False(await db.Materials.AnyAsync());
    }

    [Then(@"^the material does not exist$")]
    public async Task NoMaterial()
    {
        ExpectSucceeded();
        await using var db = await driver.DbAsync();
        Assert.False(await db.Materials.AnyAsync());
    }

    [Then(@"^(?:the change|the sale|it) is rejected with ""([^""]+)""$")]
    public void Rejected(string message) => ExpectRejected(message);

    [Then(@"^the stock of ""([^""]+)"" is " + Number + "$")]
    public async Task Stock(string name, string stock) => Assert.Equal(MaterialData.Number(stock), (await data.FindAsync(name))!.Stock);

    [Then(@"^the history of ""([^""]+)"" is ""([^""]+)""$")]
    public async Task History(string name, string expected)
    {
        var admin = await driver.AdministratorAsync();
        var history = (await driver.WithAsync<MaterialService, List<StockHistoryEntry>?>(s => s.GetHistoryAsync(admin, data.Id(name))))!;
        var actual = ServiceSteps.InEnglish(() => string.Join(", ", history.Select(h =>
            $"{Localizer[$"StockMovement_{h.Kind}"].Value.ToLowerInvariant()} {MaterialText.Change(h.Quantity)} = {h.StockAfter:0.###}")));
        Assert.Equal(expected, actual);
        Assert.All(history, h => Assert.NotNull(h.By));
    }

    // --- Sales ---

    // Reqnroll passes no argument for a group that does not match, so optional parts get their own binding.
    [Given("^" + User + " sold " + Items + "$")]
    public Task Sold(string seller, string items) => SoldTo(seller, items, null);

    [Given("^" + User + " sold " + Items + " to " + User + "$")]
    public async Task SoldTo(string seller, string items, string? buyer)
    {
        await SellsTo(seller, items, buyer);
        ExpectSucceeded();
    }

    [When("^" + User + " sells " + Items + "$")]
    public Task Sells(string seller, string items) => SellsTo(seller, items, null);

    [When("^" + User + " sells " + Items + " to " + User + "$")]
    public async Task SellsTo(string seller, string items, string? buyer)
    {
        _result = await data.SellAsync(seller, Parse(items), buyer);
        _sale = _result.Id ?? _sale;
    }

    [When("^" + User + " sells " + Items + " at the shown price " + Number + "$")]
    public async Task SellsAt(string seller, string items, string price) =>
        _result = await data.SellAsync(seller, Parse(items), shownPrice: MaterialData.Number(price));

    [When("^" + User + " takes " + Number + @" of ""([^""]+)"" for internal use with purpose ""([^""]+)""$")]
    public async Task Takes(string user, string quantity, string name, string purpose)
    {
        _result = await data.UseAsync(user, name, MaterialData.Number(quantity), purpose);
        ExpectSucceeded();
        _sale = _result.Id;
        var use = await SaleAsync();
        Assert.Equal((MaterialSaleKind.InternalUse, purpose, user, null), (use.Sale.Kind, use.Sale.Purpose, use.SoldBy!.UserName, use.Buyer));
    }

    [When("^" + User + " cancels the sale$")]
    public async Task Cancels(string userName)
    {
        var actor = await data.UserAsync(userName);
        _result = await driver.WithAsync<MaterialSaleService, MaterialResult>(s => s.CancelAsync(actor, _sale!.Value));
    }

    [When("^an administrator deletes " + User + " with owned data$")]
    public async Task DeleteUser(string userName)
    {
        var admin = await driver.AdministratorAsync();
        Assert.True((await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, true))).Succeeded);
    }

    private async Task<MaterialSaleSummary> SaleAsync() => (await data.SalesAsync()).Items.Single(s => s.Sale.Id == _sale);

    [Then("^the sale is rejected and the stock of \"([^\"]+)\" is " + Number + "$")]
    public async Task SaleRejected(string name, string stock)
    {
        ExpectRejected();
        Assert.Empty((await data.SalesAsync()).Items);
        await Stock(name, stock);
    }

    [Then("^the total of the sale is " + Number + "$")]
    public async Task Total(string total) => Assert.Equal(MaterialData.Number(total), (await SaleAsync()).Sale.Total);

    [Then("^the sale has no buyer and its total is " + Number + "$")]
    public async Task NoBuyer(string total)
    {
        var sale = await SaleAsync();
        Assert.Null(sale.Buyer);
        Assert.Null(sale.Sale.BuyerId);
        Assert.Equal(MaterialData.Number(total), sale.Sale.Total);
    }

    [Then("^the purchases of " + User + @" are ""([^""]+)""$")]
    public async Task Purchases(string userName, string expected)
    {
        var purchases = await driver.WithAsync<MaterialSaleService, List<MaterialSale>>(s => s.GetMineAsync(driver.Principal(userName)));
        Assert.Equal(expected, string.Join(", ", purchases.SelectMany(p => p.Lines).Select(l => $"{l.Quantity:0.###} {l.MaterialName}")));
    }

    [Then("^the revenue is " + Number + " and the value of internal use is " + Number + "$")]
    public async Task Sums(string revenue, string value)
    {
        var sales = await data.SalesAsync();
        Assert.Equal((MaterialData.Number(revenue), MaterialData.Number(value)), (sales.Revenue, sales.InternalUseValue));
    }

    // --- Stocktaking ---

    private async Task<MaterialResult> TakeAsync(Func<StocktakingService, ClaimsPrincipal, Task<MaterialResult>> action, ClaimsPrincipal? actor = null)
    {
        actor ??= await driver.AdministratorAsync();
        return _result = await driver.WithAsync<StocktakingService, MaterialResult>(s => action(s, actor));
    }

    [Given(@"^an open stocktaking of ""([^""]+)"" with " + Number + " sheets$")]
    public async Task OpenStocktaking(string name, string stock)
    {
        await data.CreateAsync(name, MaterialData.Number(stock));
        await TakeAsync((s, admin) => s.StartAsync(admin));
        ExpectSucceeded();
        _stocktaking = _result!.Id;
    }

    [When(@"^an administrator starts a stocktaking$")]
    public Task Start() => TakeAsync((s, admin) => s.StartAsync(admin));

    [When("^" + User + " starts a stocktaking$")]
    public async Task UserStarts(string userName)
    {
        await data.CreateAsync("Acrylic glass 3 mm", 20);
        var actor = await data.UserAsync(userName);
        await TakeAsync((s, a) => s.StartAsync(a), actor);
    }

    [When("^an administrator counts " + Number + @" of ""([^""]+)""$")]
    public async Task Counts(string counted, string name)
    {
        await TakeAsync((s, admin) => s.CountAsync(admin, _stocktaking!.Value, data.Id(name), MaterialData.Number(counted)));
        ExpectSucceeded();
    }

    [When(@"^an administrator completes the stocktaking$")]
    public Task Completes() => TakeAsync((s, admin) => s.CompleteAsync(admin, _stocktaking!.Value));

    [When(@"^an administrator discards the stocktaking$")]
    public async Task Discards()
    {
        await TakeAsync((s, admin) => s.DiscardAsync(admin, _stocktaking!.Value));
        ExpectSucceeded();
    }

    [Then(@"^it is rejected and no stocktaking exists$")]
    public async Task StartRejected()
    {
        ExpectRejected();
        await NoStocktaking();
    }

    [Then(@"^no stocktaking exists$")]
    public async Task NoStocktaking()
    {
        await using var db = await driver.DbAsync();
        Assert.False(await db.Stocktakings.AnyAsync());
        Assert.False(await db.StocktakingLines.AnyAsync());
    }

    [Then(@"^the difference of ""([^""]+)"" is (-?\d+)$")]
    public async Task Difference(string name, int difference)
    {
        var admin = await driver.AdministratorAsync();
        var stocktaking = (await driver.WithAsync<StocktakingService, Stocktaking?>(s => s.GetAsync(admin, _stocktaking!.Value)))!;
        Assert.Equal(difference, stocktaking.Lines.Single(l => l.MaterialId == data.Id(name)).Difference);
    }

    [Then(@"^""([^""]+)"" is not counted$")]
    public async Task NotCounted(string name)
    {
        var admin = await driver.AdministratorAsync();
        var stocktaking = (await driver.WithAsync<StocktakingService, Stocktaking?>(s => s.GetAsync(admin, _stocktaking!.Value)))!;
        Assert.Null(stocktaking.Lines.Single(l => l.MaterialId == data.Id(name)).Counted);
    }

    // --- Event log ---

    private async Task<(EventLogEntry Entry, string Text)> EventAsync(string phrase)
    {
        await using var db = await driver.DbAsync();
        var entries = await db.EventLogEntries.AsNoTracking().Where(e => e.Category == EventCategory.Materials).ToListAsync();
        return Assert.Single(entries.Select(e => (Entry: e, Text: ServiceSteps.InEnglish(() => EventText.Format(Localizer, e)))),
            e => e.Text.Contains(phrase, StringComparison.OrdinalIgnoreCase));
    }

    [Then("^the event log contains \"([^\"]+)\" naming " + User + @", ""([^""]+)"" and ""([^""]+)""$")]
    public async Task EventNaming(string phrase, string actor, string material, string reason)
    {
        var (entry, text) = await EventAsync(phrase);
        Assert.Equal(actor, entry.ActorName);
        Assert.Contains(material, text);
        Assert.Contains(reason, text);
    }

    [Then("^the event log contains \"([^\"]+)\" naming " + User + @" and ""([^""]+)"" but not ""([^""]+)""$")]
    public async Task EventWithoutBuyer(string phrase, string actor, string material, string buyer)
    {
        var (entry, text) = await EventAsync(phrase);
        Assert.Equal(actor, entry.ActorName);
        Assert.Contains(material, text);
        Assert.DoesNotContain(buyer, text);
        Assert.DoesNotContain(entry.Details, d => d.Value.Contains(buyer) || d.Value == driver.User(buyer).Id);
    }

    [Then(@"^the event log contains ""([^""]+)"" with (\d+) corrected material$")]
    public async Task EventWithCount(string phrase, string count) =>
        Assert.Equal(count, (await EventAsync(phrase)).Entry.Details[EventDetailKeys.Count]);
}
