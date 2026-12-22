using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Pages of the material shop. Prices are 8.50 per sheet; quantities and amounts are checked in English.</summary>
[Binding]
[Scope(Feature = "material-shop-ui")]
public sealed class MaterialShopUiSteps(SlotterDriver driver, MaterialData data, NavigationSteps navigation)
{
    private const string MaterialName = @"""([^""]+)""";

    private async Task<ILocator> RowAsync(string text) => (await driver.PageAsync()).Locator("tbody tr").Filter(new() { HasText = text });

    private async Task ClickAsync(string key, ILocator? within = null)
    {
        within ??= (await driver.PageAsync()).Locator(".mud-main-content");
        await within.GetByRole(AriaRole.Button, new() { Name = driver.Text(key), Exact = true }).ClickAsync();
    }

    private async Task ConfirmAsync(string key) => await ClickAsync(key, (await driver.PageAsync()).GetByRole(AriaRole.Dialog));

    private async Task<ILocator> FieldAsync(string key) => (await driver.PageAsync()).GetByLabel(new Regex("^" + Regex.Escape(driver.Text(key)) + @"\*?$"));

    private static async Task ExpectAmountAsync(ILocator locator, string amount) =>
        await Expect(locator).ToContainTextAsync(new Regex($@"(?<![\d.,]){Regex.Escape(amount)}(?!\d)"));

    // --- Data ---

    [Given("^the materials " + MaterialName + @" with (\d+) sheets? and " + MaterialName + @" with (\d+) sheets?$")]
    public async Task Materials(string first, decimal firstStock, string second, decimal secondStock)
    {
        await data.CreateAsync(first, firstStock);
        await data.CreateAsync(second, secondStock);
    }

    [Given(@"^a sale of (\d+) and an internal use of (\d+) of " + MaterialName + @" at 8\.50$")]
    public async Task SaleAndInternalUse(decimal sold, decimal used, string name)
    {
        await data.CreateAsync(name, 20);
        Assert.True((await data.SellAsync(MaterialData.Seller, [(name, sold)])).Succeeded);
        Assert.True((await data.UseAsync(MaterialData.Seller, name, used, "Workshop")).Succeeded);
    }

    [Given(@"^""(\w+)"" sold (\d+) of " + MaterialName + @" at 8\.50 to ""(\w+)""$")]
    public async Task SoldTo(string seller, decimal quantity, string name, string buyer)
    {
        await data.CreateAsync(name, 20);
        Assert.True((await data.SellAsync(seller, [(name, quantity)], buyer)).Succeeded);
    }

    // --- Materials ---

    [When(@"^the user searches the materials for ""([^""]+)""$")]
    public async Task Search(string term) => await (await FieldAsync("List_Search")).FillAsync(term);

    [Then("^only " + MaterialName + " is listed$")]
    public async Task OnlyListed(string name)
    {
        var rows = (await driver.PageAsync()).Locator("tbody tr");
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows).ToContainTextAsync(name);
    }

    [Then("^" + MaterialName + @" is listed with ""([^""]+)""$")]
    public async Task ListedWith(string name, string text) => await Expect(await RowAsync(name)).ToContainTextAsync(text);

    [Then("^" + MaterialName + @" is listed with ""([^""]+)"" and " + MaterialName + @" with ""([^""]+)""$")]
    public async Task BothListed(string first, string firstText, string second, string secondText)
    {
        await ListedWith(first, firstText);
        await ListedWith(second, secondText);
    }

    [Then(@"^the ""New material"" button is not shown$")]
    public async Task NoNewButton() =>
        await Expect((await driver.PageAsync()).GetByRole(AriaRole.Link, new() { Name = driver.Text("Mat_New") })).ToHaveCountAsync(0);

    [When("^the user saves the material " + MaterialName + @" of type ""([^""]+)"" with price ([\d.]+) and opening stock (\d+)$")]
    public async Task SaveMaterial(string name, string type, string price, string stock)
    {
        await SlotterDriver.FillAsync(await FieldAsync("Mat_Name"), name);
        await SlotterDriver.FillAsync(await FieldAsync("Mat_Type"), type);
        await SlotterDriver.FillAsync(await FieldAsync("Mat_Price"), price);
        await SlotterDriver.FillAsync(await FieldAsync("Mat_OpeningStock"), stock);
        await ClickAsync("Res_Form_Save");
        await Expect(await driver.PageAsync()).ToHaveURLAsync(new Regex("/materials$"));
    }

    [When("^an authorized user opens the stock page of " + MaterialName + "$")]
    public Task OpenStock(string name) => navigation.AuthorizedUserOpens($"/materials/{data.Id(name)}/stock");

    [When(@"^the user writes off (\d+) with reason ""([^""]+)""$")]
    public async Task WriteOff(string quantity, string reason)
    {
        var form = (await driver.PageAsync()).GetByTestId("Mat_WriteOff");
        await SlotterDriver.FillAsync(form.GetByLabel(driver.Text("Mat_Quantity")), quantity);
        await SlotterDriver.FillAsync(form.GetByLabel(driver.Text("Mat_Reason")), reason);
        await ClickAsync("Mat_WriteOff", form);
    }

    [Then(@"^the history shows a write-off of (\d+) with ""([^""]+)"" and the stock ""([^""]+)""$")]
    public async Task HistoryShows(string quantity, string reason, string stock)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("material-stock")).ToContainTextAsync(stock);
        var row = page.GetByTestId("stock-history").Locator("tbody tr").First;
        await Expect(row).ToContainTextAsync(driver.Text("StockMovement_WriteOff"));
        await Expect(row).ToContainTextAsync("-" + quantity);
        await Expect(row).ToContainTextAsync(reason);
    }

    // --- Selling ---

    [When(@"^the user enters (\d+) of " + MaterialName + "$")]
    public async Task Enter(string quantity, string name)
    {
        var page = await driver.PageAsync();
        var row = page.GetByTestId("sell-row").Last;
        await row.GetByLabel(driver.Text("Sell_Material"), new() { Exact = true }).ClickAsync();
        await page.Locator(".mud-popover-open").GetByText(name, new() { Exact = true }).ClickAsync();
        await Expect(row.GetByLabel(driver.Text("Sell_Material"), new() { Exact = true })).ToHaveValueAsync(name);
        await SlotterDriver.FillAsync(row.GetByLabel(driver.Text("Mat_Quantity")), quantity);
    }

    [Then(@"^the total shown is ([\d.]+)$")]
    public async Task TotalShown(string total) => await ExpectAmountAsync((await driver.PageAsync()).GetByTestId("sell-total"), total);

    [When(@"^the user records it$")]
    public async Task Record()
    {
        await ClickAsync("Sell_RecordSale");
        // Success shows a message, a problem marks the row; either means the server has answered.
        var page = await driver.PageAsync();
        await Expect(page.Locator(".mud-snackbar").Or(page.GetByTestId("sell-row").Locator(".mud-input-error")).First).ToBeVisibleAsync();
    }

    [When(@"^the user chooses ""Internal use""$")]
    public async Task ChooseInternalUse() =>
        await (await driver.PageAsync()).GetByRole(AriaRole.Radio, new() { Name = driver.Text("Sell_Kind_InternalUse") }).ClickAsync();

    [Then(@"^the page shows the field ""Purpose"" and not the field ""Buyer""$")]
    public async Task PurposeNotBuyer()
    {
        await Expect(await FieldAsync("Sell_Purpose")).ToBeVisibleAsync();
        await Expect(await FieldAsync("Sell_Buyer")).ToHaveCountAsync(0);
    }

    [Then(@"^the row shows ""([^""]+)""$")]
    public async Task RowShows(string message) => await Expect((await driver.PageAsync()).GetByTestId("sell-row")).ToContainTextAsync(message);

    // --- Sales and purchases ---

    [Then(@"^the page shows the revenue ([\d.]+) and the value of internal use ([\d.]+)$")]
    public async Task Sums(string revenue, string value)
    {
        var page = await driver.PageAsync();
        await ExpectAmountAsync(page.GetByTestId("sales-revenue"), revenue);
        await ExpectAmountAsync(page.GetByTestId("sales-internal-value"), value);
    }

    [Then(@"^one of (\d+) listed entries is marked ""([^""]+)""$")]
    public async Task OneMarked(int count, string mark)
    {
        var rows = (await driver.PageAsync()).GetByTestId("sales-list").Locator("tbody tr");
        await Expect(rows).ToHaveCountAsync(count);
        await Expect(rows.Filter(new() { HasText = mark })).ToHaveCountAsync(1);
    }

    /// <summary>The sale is the entry that is not marked as internal use.</summary>
    [When(@"^the user cancels the sale and confirms$")]
    public async Task CancelSale()
    {
        var sale = (await driver.PageAsync()).GetByTestId("sales-list").Locator("tbody tr").Filter(new() { HasNotText = driver.Text("Sell_Kind_InternalUse") });
        await ClickAsync("Sales_Cancel", sale);
        await ConfirmAsync("Sales_Cancel");
    }

    [Then(@"^the purchase of (\d+) of " + MaterialName + @" is listed with ([\d.]+)$")]
    public async Task PurchaseListed(string quantity, string name, string total)
    {
        var row = await RowAsync($"{quantity} sheets {name}");
        await Expect(row).ToHaveCountAsync(1);
        await ExpectAmountAsync(row, total);
    }

    // --- Stocktaking ---

    [When(@"^the user starts a stocktaking$")]
    public async Task Start()
    {
        await ClickAsync("Stk_Start");
        await Expect(await driver.PageAsync()).ToHaveURLAsync(new Regex(@"/materials/stocktaking/\d+$"));
    }

    [When(@"^the user enters the count (\d+) for " + MaterialName + "$")]
    public async Task Count(string counted, string name)
    {
        var input = (await driver.PageAsync()).GetByLabel(driver.Text("Stk_CountOf", name));
        await SlotterDriver.FillAsync(input, counted);
        await input.PressAsync("Tab");
    }

    [Then(@"^the page shows the difference (-?\d+) for " + MaterialName + "$")]
    public async Task Difference(string difference, string name) =>
        await Expect((await RowAsync(name)).GetByTestId("difference")).ToHaveTextAsync(new Regex($@"^\s*{difference}\s*$"));

    [When(@"^the user completes the stocktaking and confirms$")]
    public async Task Complete()
    {
        await ClickAsync("Stk_Complete");
        await ConfirmAsync("Stk_Complete");
        await Expect((await driver.PageAsync()).GetByText(driver.Text("Stk_CompleteDone"))).ToBeVisibleAsync();
    }
}
