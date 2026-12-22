using Slotter.EventLog;
using Slotter.Materials;

namespace Slotter.Tests.Materials;

public sealed class StocktakingServiceTests : MaterialTestBase
{
    [Fact]
    public async Task Completing_adds_the_differences_to_the_current_stock()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        var board = await MaterialAsync("Board", stock: 50);
        var cable = await MaterialAsync("Cable", stock: 2.5m, unit: MaterialUnit.Metre);
        var hidden = await MaterialAsync("Hidden", offered: false);
        var id = Ok(await Stocktakings.StartAsync(Admin));
        await SellAsync(glass, 1);
        Ok(await Stocktakings.CountAsync(Admin, id, glass, 17));
        Ok(await Stocktakings.CountAsync(Admin, id, cable, 2.5m));
        Ok(await Stocktakings.CountAsync(Admin, id, hidden, 25));
        Assert.Equal(19m, await StockAsync(glass));
        await SellAsync(glass, 3);
        Ok(await Stocktakings.CompleteAsync(Admin, id));

        // Counted 17 of 19: 2 missing. 3 sold after the count: 16 - 2 = 14.
        Assert.Equal((14m, 50m, 2.5m, 25m), (await StockAsync(glass), await StockAsync(board), await StockAsync(cable), await StockAsync(hidden)));
        await AssertLedgerAsync();
        Assert.Equal((StockMovementKind.Stocktaking, -2m), (await Materials.GetHistoryAsync(Admin, glass))!.Select(h => (h.Kind, h.Quantity)).First());
        Assert.Single((await Materials.GetHistoryAsync(Admin, cable))!);

        var summary = Assert.Single((await Stocktakings.GetAllAsync(Admin))!);
        Assert.Equal((4, 3, 2), (summary.Materials, summary.Counted, summary.Differences));
        Assert.Equal((AdminUser.Id, AdminUser.Id), (summary.StartedBy!.Id, summary.CompletedBy!.Id));
        var entry = (await F.EventsAsync()).Last();
        Assert.Equal((EventTypes.Materials.StocktakingCompleted, "2"), (entry.Type, entry.Details[EventDetailKeys.Count]));

        Rejected(MaterialProblemCode.StocktakingCompleted, await Stocktakings.CountAsync(Admin, id, glass, 1));
        Rejected(MaterialProblemCode.StocktakingCompleted, await Stocktakings.CompleteAsync(Admin, id));
        Rejected(MaterialProblemCode.StocktakingCompleted, await Stocktakings.DiscardAsync(Admin, id));
        Ok(await Stocktakings.StartAsync(Admin));
    }

    [Fact]
    public async Task Stock_that_would_become_negative_rejects_completion()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        var board = await MaterialAsync("Board");
        var id = Ok(await Stocktakings.StartAsync(Admin));
        Ok(await Stocktakings.CountAsync(Admin, id, glass, 2));
        Ok(await Stocktakings.CountAsync(Admin, id, board, 10));
        await SellAsync(glass, 5);

        var problem = Assert.Single((await Stocktakings.CompleteAsync(Admin, id)).Problems);
        Assert.Equal((MaterialProblemCode.CountAgain, "Glass"), (problem.Code, problem.MaterialName));
        Assert.Equal((15m, 20m), (await StockAsync(glass), await StockAsync(board)));
        var lines = (await Stocktakings.GetAsync(Admin, id))!.Lines.ToDictionary(l => l.MaterialId);
        Assert.Equal((null, null), (lines[glass].Counted, lines[glass].StockAtCount));
        Assert.Equal((10m, 20m), (lines[board].Counted, lines[board].StockAtCount));

        Ok(await Stocktakings.CountAsync(Admin, id, glass, 14));
        Ok(await Stocktakings.CompleteAsync(Admin, id));
        Assert.Equal((14m, 10m), (await StockAsync(glass), await StockAsync(board)));
    }

    [Fact]
    public async Task Counts_can_be_removed_and_a_stocktaking_discarded()
    {
        await InitShopAsync();
        Rejected(MaterialProblemCode.NoMaterials, await Stocktakings.StartAsync(Admin));
        var glass = await MaterialAsync("Glass");
        var id = Ok(await Stocktakings.StartAsync(Admin));
        Rejected(MaterialProblemCode.StocktakingOpen, await Stocktakings.StartAsync(Admin));
        Rejected(MaterialProblemCode.QuantityNotWhole, await Stocktakings.CountAsync(Admin, id, glass, 1.5m));
        Rejected(MaterialProblemCode.NotFound, await Stocktakings.CountAsync(Admin, id, 999, 1));
        Rejected(MaterialProblemCode.NotFound, await Stocktakings.CountAsync(Admin, 999, glass, 1));
        Ok(await Stocktakings.CountAsync(Admin, id, glass, 0));
        Assert.Equal(-20m, Assert.Single((await Stocktakings.GetAsync(Admin, id))!.Lines).Difference);
        Ok(await Stocktakings.CountAsync(Admin, id, glass, null));
        Rejected(MaterialProblemCode.NothingCounted, await Stocktakings.CompleteAsync(Admin, id));

        Ok(await Stocktakings.DiscardAsync(Admin, id));
        Assert.Empty((await Stocktakings.GetAllAsync(Admin))!);
        Assert.Equal(20m, await StockAsync(glass));
    }

    [Fact]
    public async Task Everything_needs_the_permission()
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        var id = Ok(await Stocktakings.StartAsync(Admin));
        var seller = P(Assistant);

        Assert.Null(await Stocktakings.GetAllAsync(seller));
        Assert.Null(await Stocktakings.GetAsync(seller, id));
        Rejected(MaterialProblemCode.NotAllowed, await Stocktakings.StartAsync(seller));
        Rejected(MaterialProblemCode.NotAllowed, await Stocktakings.CountAsync(seller, id, glass, 1));
        Rejected(MaterialProblemCode.NotAllowed, await Stocktakings.CompleteAsync(seller, id));
        Rejected(MaterialProblemCode.NotAllowed, await Stocktakings.DiscardAsync(seller, id));
    }
}
