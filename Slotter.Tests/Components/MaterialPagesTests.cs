using System.Globalization;
using Bunit;
using Microsoft.EntityFrameworkCore;
using MudBlazor;
using Slotter.Authorization;
using Slotter.Components.Pages.Materials;
using Slotter.Data;
using Slotter.Materials;

namespace Slotter.Tests.Components;

/// <summary>Pages of the material shop (material-shop-ui).</summary>
public sealed class MaterialPagesTests : PageTestContext
{
    private ApplicationUser _admin = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _admin = await SignInAsync("admin", [.. Permissions.All]);
    }

    private async Task<int> MaterialAsync(string name, decimal stock = 20, MaterialUnit unit = MaterialUnit.Sheet, bool offered = true) =>
        Ok(await WithAsync<MaterialService, MaterialResult>(s => s.SaveAsync(User,
            new Material { Name = name, Type = "Glass", Price = 8.5m, Stock = stock, Unit = unit, Offered = offered, Description = "50 × 25 cm" })));

    private async Task<int> SellAsync(int material, decimal quantity, string? buyerId = null, MaterialSaleKind kind = MaterialSaleKind.Sale) =>
        Ok(await WithAsync<MaterialSaleService, MaterialResult>(s => s.SellAsync(User, new(kind, [new(material, quantity)], buyerId, "Workshop"))));

    private static int Ok(MaterialResult result)
    {
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    private Task<Material> LoadAsync(int id) => DbAsync(db => db.Materials.AsNoTracking().SingleAsync(m => m.Id == id));

    private static AngleSharp.Dom.IElement Row<T>(IRenderedComponent<T> page, string text) where T : Microsoft.AspNetCore.Components.IComponent =>
        page.FindAll("tbody tr").Single(r => r.TextContent.Contains(text));

    [Fact]
    public async Task List_shows_functions_only_with_permission()
    {
        await MaterialAsync("Acrylic glass", stock: 1);
        await MaterialAsync("Old board", stock: 0, offered: false);

        var page = RenderPage<MaterialList>();
        page.WaitForElement("tbody tr");
        Assert.Contains("1 sheet", Row(page, "Acrylic glass").TextContent);
        Assert.Contains("Out of stock", Row(page, "Old board").TextContent);
        Assert.Contains("Not offered", Row(page, "Old board").TextContent);

        await ActAsAsync(await App.CreateUserAsync("jdoe"));
        page = RenderPage<MaterialList>();
        page.WaitForElement("tbody tr");
        Assert.Empty(page.FindAll("tbody button, tbody a"));
        Assert.DoesNotContain("New material", page.Markup);
        Assert.DoesNotContain("Old board", page.Markup);
    }

    [Fact]
    public async Task Delete_reports_a_material_in_use()
    {
        var used = await MaterialAsync("Used");
        await MaterialAsync("Unused");
        await SellAsync(used, 1);
        var page = RenderPage<MaterialList>();
        page.WaitForElement("tbody tr");

        foreach (var name in new[] { "Used", "Unused" })
        {
            var row = page.FindAll("tbody tr").Single(r => r.QuerySelector("a")!.TextContent == name);
            var click = page.InvokeAsync(() => row.QuerySelector("button[aria-label='Delete']")!.ClickAsync(new()));
            await AnswerDialogAsync("Delete");
            await click;
        }

        page.WaitForAssertion(() => Assert.Single(page.FindAll("tbody tr")));
        Assert.Contains(Snackbars(), s => s.Contains("can no longer be deleted"));
        Assert.Contains("\"Unused\" deleted.", Snackbars());
    }

    [Fact]
    public async Task New_material_shows_errors_at_the_fields_and_is_saved()
    {
        var page = RenderPage<MaterialEdit>();
        page.WaitForElement("input");
        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.Contains("Enter a name.", page.Markup));
        Assert.Contains("Enter a type.", page.Markup);

        await FillAsync(page, "Name", "Cable");
        await FillAsync(page, "Type", "Electronics");
        await SelectAsync(page, "Unit", "m");
        await FillAsync(page, "Price per unit", "1.25");
        await FillAsync(page, "Opening stock", "12.5");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/materials", Navigation.Uri));
        var saved = await DbAsync(db => db.Materials.SingleAsync());
        Assert.Equal(("Cable", MaterialUnit.Metre, 1.25m, 12.5m), (saved.Name, saved.Unit, saved.Price, saved.Stock));
    }

    [Fact]
    public async Task Edit_keeps_unit_and_stock()
    {
        var id = await MaterialAsync("Acrylic glass");
        var page = RenderPage<MaterialEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        Assert.DoesNotContain("Opening stock", page.Markup);
        await FillAsync(page, "Price per unit", "9");
        await ClickAsync(page, "Save");

        await EventuallyAsync(async () => (await LoadAsync(id)).Price == 9);
        Assert.Equal(20m, (await LoadAsync(id)).Stock);

        var missing = RenderPage<MaterialEdit>(p => p.Add(x => x.Id, 999));
        missing.WaitForAssertion(() => Assert.Contains("The material does not exist (anymore).", missing.Markup));
    }

    [Fact]
    public async Task Stock_page_records_delivery_and_write_off()
    {
        var id = await MaterialAsync("Acrylic glass");
        var page = RenderPage<MaterialStock>(p => p.Add(x => x.Id, id));
        page.WaitForElement("tbody tr");

        await ClickAsync(page, "Write off");
        page.WaitForAssertion(() => Assert.Contains("Enter a reason.", page.Markup));
        await FillAsync(page, "Reason", "Broken");
        foreach (var invalid in new[] { "0.5", "1.5" })
        {
            await FillAsync(page, "Quantity", invalid, nth: 1);
            page.WaitForAssertion(() => Assert.DoesNotContain("Enter a whole number.", page.Markup));
            await ClickAsync(page, "Write off");
            page.WaitForAssertion(() => Assert.Contains("Enter a whole number.", page.Markup));
        }

        await FillAsync(page, "Quantity", "2", nth: 1);
        await ClickAsync(page, "Write off");
        page.WaitForAssertion(() => Assert.Contains("Stock: 18 sheets", page.Markup));
        await FillAsync(page, "Quantity", "10", nth: 0);
        await ClickAsync(page, "Record delivery");
        page.WaitForAssertion(() => Assert.Contains("Stock: 28 sheets", page.Markup));

        var rows = page.FindAll("tbody tr").Select(r => r.TextContent).ToList();
        Assert.Contains("Delivery", rows[0]);
        Assert.Contains("+10", rows[0]);
        Assert.Contains("Broken", rows[1]);
        Assert.Contains("Opening stock", rows[2]);

        var missing = RenderPage<MaterialStock>(p => p.Add(x => x.Id, 999));
        missing.WaitForAssertion(() => Assert.Contains("The material does not exist (anymore).", missing.Markup));
    }

    private async Task ChooseMaterialAsync(IRenderedComponent<MaterialSell> page, string name, int row = 0)
    {
        await page.InvokeAsync(() => Field(page, "Material", row).FocusAsync(new()));
        await page.InvokeAsync(() => Field(page, "Material", row).InputAsync(new() { Value = name }));
        Popovers!.WaitForAssertion(() => Assert.Contains(Popovers.FindAll(".mud-list-item"), i => i.TextContent.Trim() == name), TimeSpan.FromSeconds(5));
        await Popovers.InvokeAsync(() => Popovers.FindAll(".mud-list-item").First(i => i.TextContent.Trim() == name).ClickAsync(new()));
        page.WaitForAssertion(() => Assert.Equal(name, Field(page, "Material", row).GetAttribute("value")));
    }

    [Fact]
    public async Task Sell_several_materials_after_correcting_a_row()
    {
        var glass = await MaterialAsync("Acrylic glass");
        var board = await MaterialAsync("Finnboard", stock: 1);
        var page = RenderPage<MaterialSell>();
        page.WaitForElement("[data-testid='sell-row']");
        await ChooseMaterialAsync(page, "Acrylic glass");
        await page.InvokeAsync(() => Field(page, "Quantity").InputAsync(new() { Value = "2" }));
        await ClickAsync(page, "Add material");
        await ChooseMaterialAsync(page, "Finnboard", 1);
        await page.InvokeAsync(() => Field(page, "Quantity", 1).InputAsync(new() { Value = "3" }));
        page.WaitForAssertion(() => Assert.Contains("42.50", page.Find("[data-testid='sell-total']").TextContent));

        await ClickAsync(page, "Record sale");
        page.WaitForAssertion(() => Assert.Contains("Only 1 sheet in stock.", page.FindAll("[data-testid='sell-row']")[1].TextContent));
        Assert.Equal(20m, (await LoadAsync(glass)).Stock);

        await page.InvokeAsync(() => page.FindAll("button[aria-label='Remove material']")[1].ClickAsync(new()));
        await ClickAsync(page, "Record sale");
        page.WaitForAssertion(() => Assert.Contains(Snackbars(), s => s.Contains("17.00")));
        Assert.Equal((18m, 1m), ((await LoadAsync(glass)).Stock, (await LoadAsync(board)).Stock));
        Assert.Contains("0.00", page.Find("[data-testid='sell-total']").TextContent);
    }

    [Fact]
    public async Task Internal_use_has_a_purpose_and_no_total()
    {
        await MaterialAsync("Acrylic glass");
        var page = RenderPage<MaterialSell>();
        page.WaitForElement("[data-testid='sell-row']");
        await ChooseAsync(page, "Internal use");
        await ChooseMaterialAsync(page, "Acrylic glass");
        await page.InvokeAsync(() => Field(page, "Quantity").InputAsync(new() { Value = "4" }));
        await FillAsync(page, "Purpose", "Workshop");
        page.WaitForAssertion(() => Assert.Contains("Material value: ", page.Markup));
        Assert.DoesNotContain("34", page.Find("[data-testid='sell-total']").TextContent);
        await ClickAsync(page, "Record internal use");

        page.WaitForAssertion(() => Assert.Contains("Internal use recorded.", Snackbars()));
        var sale = await DbAsync(db => db.MaterialSales.SingleAsync());
        Assert.Equal((MaterialSaleKind.InternalUse, "Workshop", _admin.Id), (sale.Kind, sale.Purpose, sale.SoldById));
    }

    [Fact]
    public void Selling_without_offered_materials_shows_a_hint()
    {
        var page = RenderPage<MaterialSell>();
        page.WaitForAssertion(() => Assert.Contains("No materials are offered.", page.Markup));
    }

    [Fact]
    public async Task Sales_are_filtered_and_cancelled()
    {
        var jdoe = await App.CreateUserAsync("jdoe");
        var glass = await MaterialAsync("Acrylic glass");
        await SellAsync(glass, 2, jdoe.Id);
        await SellAsync(glass, 4, kind: MaterialSaleKind.InternalUse);
        var page = RenderPage<MaterialSalesList>();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        Assert.Contains("Workshop", page.FindAll("tbody tr")[0].TextContent);
        Assert.Contains("jdoe", page.FindAll("tbody tr")[1].TextContent);
        await SelectAsync(page, "Kind", "Sale");
        page.WaitForAssertion(() => Assert.Single(page.FindAll("tbody tr")));
        Assert.Contains("34.00", page.Find("[data-testid='sales-internal-value']").TextContent);

        var cancel = ClickAsync(page, "Cancel entry");
        await AnswerDialogAsync("Cancel entry");
        await cancel;

        page.WaitForAssertion(() => Assert.Contains("No sales in this period.", page.Markup));
        Assert.Contains("0.00", page.Find("[data-testid='sales-revenue']").TextContent);
        await page.InvokeAsync(() => page.FindAll("label.mud-switch").Single(l => l.TextContent.Contains("Show cancelled"))
            .QuerySelector("input")!.ChangeAsync(new() { Value = true }));
        page.WaitForAssertion(() => Assert.Contains("Cancelled on", Row(page, "jdoe").TextContent));

        await ActAsAsync(jdoe);
        var purchases = RenderPage<MaterialPurchases>();
        purchases.WaitForElement("tbody tr");
        Assert.Contains("Cancelled", Row(purchases, "2 sheets Acrylic glass").TextContent);
    }

    [Fact]
    public async Task Stocktaking_from_start_to_completion()
    {
        var glass = await MaterialAsync("Acrylic glass");
        await MaterialAsync("Finnboard", stock: 50);
        var list = RenderPage<StocktakingList>();
        list.WaitForAssertion(() => Assert.Contains("No stocktaking yet.", list.Markup));
        await ClickAsync(list, "Start stocktaking");
        list.WaitForAssertion(() => Assert.Contains("/materials/stocktaking/", Navigation.Uri));
        var id = int.Parse(Navigation.Uri.Split('/')[^1], CultureInfo.InvariantCulture);

        var page = RenderPage<StocktakingDetails>(p => p.Add(x => x.Id, id));
        page.WaitForElement("tbody input");
        Task Count(string value) => page.InvokeAsync(() =>
            page.Find("input[aria-label='Counted quantity of Acrylic glass']").ChangeAsync(new() { Value = value }));
        await Count("1.5");
        page.WaitForAssertion(() => Assert.Contains("Enter a whole number.", page.Markup));
        await ClickAsync(page, "Complete stocktaking");
        Assert.Contains("Not saved. Correct the marked errors.", Snackbars());
        await Count("18");
        page.WaitForAssertion(() => Assert.Contains("-2", Row(page, "Acrylic glass").QuerySelector("[data-testid='difference']")!.TextContent));
        Assert.Contains("1 of 2 counted", page.Markup);
        Assert.Equal(20m, (await LoadAsync(glass)).Stock);

        var complete = ClickAsync(page, "Complete stocktaking");
        await AnswerDialogAsync("Complete stocktaking");
        await complete;
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("tbody input")));
        Assert.Contains("Not counted", Row(page, "Finnboard").TextContent);
        Assert.Equal(18m, (await LoadAsync(glass)).Stock);

        list = RenderPage<StocktakingList>();
        list.WaitForAssertion(() => Assert.Contains("Completed", list.Markup));
    }

    [Fact]
    public async Task Stocktaking_without_counts_is_rejected_and_can_be_discarded()
    {
        var list = RenderPage<StocktakingList>();
        list.WaitForAssertion(() => Assert.Contains("No stocktaking yet.", list.Markup));
        await ClickAsync(list, "Start stocktaking");
        list.WaitForAssertion(() => Assert.Contains("There are no materials to count.", Snackbars()));

        await MaterialAsync("Acrylic glass");
        var id = Ok(await WithAsync<StocktakingService, MaterialResult>(s => s.StartAsync(User)));
        var page = RenderPage<StocktakingDetails>(p => p.Add(x => x.Id, id));
        page.WaitForElement("tbody input");
        var complete = ClickAsync(page, "Complete stocktaking");
        await AnswerDialogAsync("Complete stocktaking");
        await complete;
        page.WaitForAssertion(() => Assert.Contains("Count at least one material.", page.Markup));

        var discard = ClickAsync(page, "Discard stocktaking");
        await AnswerDialogAsync("Discard stocktaking");
        await discard;
        page.WaitForAssertion(() => Assert.EndsWith("/materials/stocktaking", Navigation.Uri));
        Assert.False(await DbAsync(db => db.Stocktakings.AnyAsync()));

        var missing = RenderPage<StocktakingDetails>(p => p.Add(x => x.Id, id));
        missing.WaitForAssertion(() => Assert.Contains("The stocktaking does not exist (anymore).", missing.Markup));
    }

    /// <summary>Two clicks that both reach the server before the button is shown as disabled.</summary>
    private static Task DoubleClickAsync(IRenderedComponent<Microsoft.AspNetCore.Components.IComponent> page, string text)
    {
        var click = page.FindComponents<MudButton>().Single(b => b.FindAll("button").Any(e => e.TextContent.Trim() == text)).Instance.OnClick;
        return page.InvokeAsync(() => Task.WhenAll(click.InvokeAsync(new()), click.InvokeAsync(new())));
    }

    [Fact]
    public async Task Double_click_saves_once()
    {
        var id = await MaterialAsync("Acrylic glass");
        var sell = RenderPage<MaterialSell>();
        sell.WaitForElement("[data-testid='sell-row']");
        await ChooseMaterialAsync(sell, "Acrylic glass");
        await sell.InvokeAsync(() => Field(sell, "Quantity").InputAsync(new() { Value = "2" }));
        await DoubleClickAsync(sell, "Record sale");
        Assert.Equal(1, await DbAsync(db => db.MaterialSales.CountAsync()));

        var stock = RenderPage<MaterialStock>(p => p.Add(x => x.Id, id));
        stock.WaitForElement("tbody tr");
        await FillAsync(stock, "Quantity", "10", nth: 0);
        await DoubleClickAsync(stock, "Record delivery");
        Assert.Equal(28m, (await LoadAsync(id)).Stock);

        var edit = RenderPage<MaterialEdit>();
        edit.WaitForElement("form, input");
        await FillAsync(edit, "Name", "Finnboard");
        await FillAsync(edit, "Type", "Board");
        await DoubleClickAsync(edit, "Save");
        Assert.DoesNotContain("Not saved. Correct the marked errors.", Snackbars());
        Assert.Equal(2, await DbAsync(db => db.Materials.CountAsync()));
    }

    [Fact]
    public async Task Counting_a_material_leaves_the_other_fields_alone()
    {
        await MaterialAsync("Acrylic glass");
        await MaterialAsync("Finnboard", stock: 50);
        var id = Ok(await WithAsync<StocktakingService, MaterialResult>(s => s.StartAsync(User)));
        var page = RenderPage<StocktakingDetails>(p => p.Add(x => x.Id, id));
        page.WaitForElement("tbody input");
        AngleSharp.Dom.IElement Input(string name) => page.Find($"input[aria-label='Counted quantity of {name}']");
        Task Count(string name, string value) => page.InvokeAsync(() => Input(name).ChangeAsync(new() { Value = value }));

        await Count("Acrylic glass", "18");
        page.WaitForAssertion(() => Assert.Contains("1 of 2 counted", page.Markup));
        await Count("Acrylic glass", "18.5");
        page.WaitForAssertion(() => Assert.Contains("Enter a whole number.", Row(page, "Acrylic glass").TextContent));

        // The field instances stay, so the focus and a half-typed number do too; the rejected number stays with its message.
        var fields = page.FindComponents<MudNumericField<decimal?>>().Select(f => f.Instance).ToList();
        await Count("Finnboard", "49");
        page.WaitForAssertion(() => Assert.Contains("-1", Row(page, "Finnboard").QuerySelector("[data-testid='difference']")!.TextContent));
        Assert.Equal(fields, page.FindComponents<MudNumericField<decimal?>>().Select(f => f.Instance));
        Assert.Equal("18.5", Input("Acrylic glass").GetAttribute("value"));
        Assert.Contains("Enter a whole number.", Row(page, "Acrylic glass").TextContent);

        await Count("Acrylic glass", "18");
        page.WaitForAssertion(() => Assert.DoesNotContain("Enter a whole number.", page.Markup));
        Assert.Contains("2 of 2 counted", page.Markup);
    }

    [Fact]
    public async Task Changed_price_is_shown_before_the_sale_is_recorded()
    {
        var id = await MaterialAsync("Acrylic glass");
        var page = RenderPage<MaterialSell>();
        page.WaitForElement("[data-testid='sell-row']");
        await ChooseMaterialAsync(page, "Acrylic glass");
        await page.InvokeAsync(() => Field(page, "Quantity").InputAsync(new() { Value = "2" }));
        var material = await LoadAsync(id);
        material.Price = 10;
        Ok(await WithAsync<MaterialService, MaterialResult>(s => s.SaveAsync(User, material)));

        await ClickAsync(page, "Record sale");
        page.WaitForAssertion(() => Assert.Contains("The price has changed.", page.Find("[data-testid='sell-row'] [role='alert']").TextContent));
        Assert.Contains("10.00 per sheet", page.Find("[data-testid='sell-row']").TextContent);
        Assert.Contains("20.00", page.Find("[data-testid='sell-total']").TextContent);
        Assert.False(await DbAsync(db => db.MaterialSales.AnyAsync()));

        await ClickAsync(page, "Record sale");
        page.WaitForAssertion(() => Assert.Contains(Snackbars(), s => s.Contains("20.00")));
        Assert.Equal(1, await DbAsync(db => db.MaterialSales.CountAsync()));
    }

    [Fact]
    public async Task Same_number_can_be_counted_again()
    {
        var glass = await MaterialAsync("Acrylic glass");
        var id = Ok(await WithAsync<StocktakingService, MaterialResult>(s => s.StartAsync(User)));
        var page = RenderPage<StocktakingDetails>(p => p.Add(x => x.Id, id));
        page.WaitForElement("tbody input");
        Task Count() => page.InvokeAsync(() => page.Find("tbody input").ChangeAsync(new() { Value = "2" }));
        await Count();
        page.WaitForAssertion(() => Assert.Contains("1 of 1 counted", page.Markup));
        await SellAsync(glass, 5);

        var complete = ClickAsync(page, "Complete stocktaking");
        await AnswerDialogAsync("Complete stocktaking");
        await complete;
        page.WaitForAssertion(() => Assert.Contains("Count Acrylic glass again", page.Markup));
        Assert.True(string.IsNullOrEmpty(page.Find("tbody input").GetAttribute("value")));

        await Count();
        page.WaitForAssertion(() => Assert.Contains("1 of 1 counted", page.Markup));
        Assert.DoesNotContain("Count Acrylic glass again", page.Markup);
        complete = ClickAsync(page, "Complete stocktaking");
        await AnswerDialogAsync("Complete stocktaking");
        await complete;
        Assert.Equal(2m, (await LoadAsync(glass)).Stock);
    }
}
