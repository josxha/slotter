using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.EventLog;
using Slotter.Materials;
using Slotter.Users;

namespace Slotter.Tests.Materials;

public sealed class MaterialSaleServiceTests : MaterialTestBase
{
    private async Task<MaterialSaleSummary> SaleAsync(int id) => (await Sales.GetAllAsync(Admin, null, null))!.Items.Single(s => s.Sale.Id == id);

    [Fact]
    public async Task Sale_keeps_its_prices_and_reduces_all_stocks()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Acrylic glass 3 mm");
        var cable = await MaterialAsync("Cable", stock: 10, price: 1.33m, unit: MaterialUnit.Metre);
        var id = Ok(await Sales.SellAsync(P(Assistant), new(MaterialSaleKind.Sale, [new(glass, 2), new(cable, 1.5m)], Jdoe.Id, "ignored")));
        Ok(await Materials.SaveAsync(Admin, new Material { Id = glass, Name = "Renamed", Type = "Glass", Price = 100 }));

        var sale = await SaleAsync(id);
        Assert.Equal(17.00m + 2.00m, sale.Sale.Total);
        Assert.Equal("Acrylic glass 3 mm", sale.Sale.Lines.Single(l => l.MaterialId == glass).MaterialName);
        Assert.Equal((Jdoe.Id, Assistant.Id, null), (sale.Buyer!.Id, sale.SoldBy!.Id, sale.Sale.Purpose));
        Assert.Equal((18m, 8.5m), (await StockAsync(glass), await StockAsync(cable)));
        await AssertLedgerAsync();

        var entry = (await F.EventsAsync()).Single(e => e.Type == EventTypes.Materials.Sold);
        Assert.Equal((EventTypes.Materials.Sold, "2 × Acrylic glass 3 mm, 1.5 m × Cable", "19.00 EUR"), (entry.Type, entry.SubjectName, entry.Details[EventDetailKeys.Total]));
        Assert.DoesNotContain(entry.Details.Values, v => v.Contains("jdoe") || v.Contains("Doe"));
        Assert.Equal(id, Assert.Single(await Sales.GetMineAsync(P(Jdoe))).Id);
        Assert.Empty(await Sales.GetMineAsync(P(Anna)));
    }

    [Fact]
    public async Task A_problem_in_one_line_changes_nothing()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        var board = await MaterialAsync("Board", stock: 1);
        var hidden = await MaterialAsync("Hidden", offered: false);

        async Task<MaterialProblem> ProblemAsync(MaterialSaleInput input) => Assert.Single((await Sales.SellAsync(P(Assistant), input)).Problems);
        MaterialSaleInput Sale(params MaterialSaleLineInput[] lines) => new(MaterialSaleKind.Sale, lines);

        var problem = await ProblemAsync(Sale(new(glass, 1), new(board, 2)));
        Assert.Equal((MaterialProblemCode.NotEnoughStock, 1, 1m), (problem.Code, problem.Row, problem.Available));
        Assert.Equal(MaterialProblemCode.NoMaterial, (await ProblemAsync(Sale())).Code);
        Assert.Equal((MaterialProblemCode.MaterialRequired, 1), ((await ProblemAsync(Sale(new(glass, 1), new(0, 1)))) is var p ? (p.Code, p.Row) : default));
        Assert.Equal(MaterialProblemCode.MaterialTwice, (await ProblemAsync(Sale(new(glass, 1), new(glass, 1)))).Code);
        Assert.Equal(MaterialProblemCode.NotOffered, (await ProblemAsync(Sale(new MaterialSaleLineInput(hidden, 1)))).Code);
        Assert.Equal(MaterialProblemCode.QuantityNotWhole, (await ProblemAsync(Sale(new MaterialSaleLineInput(glass, 0.5m)))).Code);
        Assert.Equal(MaterialProblemCode.BuyerNotFound, (await ProblemAsync(Sale(new MaterialSaleLineInput(glass, 1)) with { BuyerId = "missing" })).Code);
        Assert.Equal(MaterialProblemCode.PurposeTooLong,
            (await ProblemAsync(new(MaterialSaleKind.InternalUse, [new(glass, 1)], Purpose: new string('x', 201)))).Code);

        Assert.Equal((20m, 1m), (await StockAsync(glass), await StockAsync(board)));
        Assert.Empty((await Sales.GetAllAsync(Admin, null, null))!.Items);
    }

    [Fact]
    public async Task Sale_at_an_outdated_price_is_rejected()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass", price: 10);
        var board = await MaterialAsync("Board", price: 2);
        MaterialSaleInput Input(MaterialSaleKind kind, decimal shown) => new(kind, [new(board, 1, 2.00m), new(glass, 2, shown)]);

        var problem = Assert.Single((await Sales.SellAsync(P(Assistant), Input(MaterialSaleKind.Sale, 8.50m))).Problems);
        Assert.Equal((MaterialProblemCode.PriceChanged, MaterialFields.Price, 1), (problem.Code, problem.Field, problem.Row));
        Assert.Equal((20m, 20m), (await StockAsync(glass), await StockAsync(board)));

        Assert.Equal(22m, (await SaleAsync(Ok(await Sales.SellAsync(P(Assistant), Input(MaterialSaleKind.Sale, 10m))))).Sale.Total);
        Ok(await Sales.SellAsync(P(Assistant), Input(MaterialSaleKind.InternalUse, 8.50m)));
    }

    [Fact]
    public async Task Internal_use_is_free_and_reported_separately()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        await SellAsync(glass, 2);
        var id = Ok(await Sales.SellAsync(P(Assistant), new(MaterialSaleKind.InternalUse, [new(glass, 4)], Jdoe.Id, " Workshop ")));

        var use = await SaleAsync(id);
        Assert.Equal((0m, 34m, "Workshop", null), (use.Sale.Total, use.Sale.Value, use.Sale.Purpose, use.Sale.BuyerId));
        Assert.Equal((StockMovementKind.InternalUse, -4m, 14m, "Workshop"),
            (await Materials.GetHistoryAsync(Admin, glass))!.Select(h => (h.Kind, h.Quantity, h.StockAfter, h.Reason)).First());
        var all = (await Sales.GetAllAsync(Admin, null, null))!;
        Assert.Equal((17m, 34m), (all.Revenue, all.InternalUseValue));
        var entry = (await F.EventsAsync()).Last();
        Assert.Equal(EventTypes.Materials.UsedInternally, entry.Type);
        Assert.Empty(entry.Details);
    }

    [Fact]
    public async Task Cancelling_returns_the_stock_once()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        var id = await SellAsync(glass, 2);

        Ok(await Sales.CancelAsync(P(Assistant), id));
        Rejected(MaterialProblemCode.AlreadyCancelled, await Sales.CancelAsync(P(Assistant), id));
        Rejected(MaterialProblemCode.NotFound, await Sales.CancelAsync(P(Assistant), 999));

        Assert.Equal(20m, await StockAsync(glass));
        await AssertLedgerAsync();
        var all = (await Sales.GetAllAsync(Admin, null, null))!;
        Assert.Equal(0m, all.Revenue);
        Assert.Equal(Assistant.Id, Assert.Single(all.Items).CancelledBy!.Id);
    }

    [Fact]
    public async Task Period_uses_local_days()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        F.Time.SetLocal(new DateTime(2027, 2, 1, 0, 30, 0)); // 31 January in UTC
        await SellAsync(glass, 1);

        Assert.Empty((await Sales.GetAllAsync(Admin, null, new DateOnly(2027, 1, 31)))!.Items);
        Assert.Single((await Sales.GetAllAsync(Admin, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 1)))!.Items);
        Assert.Empty((await Sales.GetAllAsync(Admin, new DateOnly(2027, 2, 2), null))!.Items);
        Assert.Single((await Sales.GetAllAsync(Admin, DateOnly.MinValue, DateOnly.MaxValue))!.Items);
    }

    [Fact]
    public async Task Permissions_are_checked()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        var id = await SellAsync(glass, 1);

        Rejected(MaterialProblemCode.NotAllowed, await Sales.SellAsync(P(Jdoe), new(MaterialSaleKind.Sale, [new(glass, 1)])));
        Rejected(MaterialProblemCode.NotAllowed, await Sales.CancelAsync(P(Jdoe), id));
        Assert.Null(await Sales.GetAllAsync(P(Jdoe), null, null));
        Assert.Empty(await Sales.SearchBuyersAsync(P(Jdoe), "anna"));
        Assert.Equal(["anna"], (await Sales.SearchBuyersAsync(P(Assistant), "anna")).Select(p => p.UserName));
        Assert.Empty(await Sales.SearchBuyersAsync(P(Assistant), ""));
    }

    [Fact]
    public async Task Parallel_sales_never_oversell()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass", stock: 5);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            using var scope = F.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<MaterialSaleService>()
                .SellAsync(P(Assistant), new(MaterialSaleKind.Sale, [new(glass, 1)]));
        }));

        Assert.Equal(5, results.Count(r => r.Succeeded));
        Assert.Equal(0m, await StockAsync(glass));
        await AssertLedgerAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Sales_stay_without_the_person_when_an_account_is_deleted(bool deleteOwnedData)
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        var sale = await SellAsync(glass, 2, Jdoe);
        var use = await UseAsync(glass, 1, "Workshop of Sam");
        var users = Scope.ServiceProvider.GetRequiredService<UserAdminService>();
        Assert.True((await users.DeleteAsync(Admin, Jdoe.Id, deleteOwnedData)).Succeeded);
        Assert.True((await users.DeleteAsync(Admin, Assistant.Id, deleteOwnedData)).Succeeded);

        var summary = await SaleAsync(sale);
        Assert.Equal((null, null, 17m), (summary.Buyer, summary.SoldBy, summary.Sale.Total));
        Assert.Null((await SaleAsync(use)).Sale.Purpose);
        Assert.Equal(17m, await StockAsync(glass));
        await using var db = await DbAsync();
        Assert.False(await db.StockMovements.AnyAsync(m => m.ById == Assistant.Id));
    }
}
