using System.Security.Claims;
using Slotter.Authorization;
using Slotter.EventLog;
using Slotter.Materials;

namespace Slotter.Tests.Materials;

public sealed class MaterialServiceTests : MaterialTestBase
{
    [Fact]
    public async Task Create_change_and_history()
    {
        await InitShopAsync();
        var id = await MaterialAsync("Acrylic glass 3 mm");
        Ok(await Materials.DeliverAsync(Admin, id, 10, " Invoice 12 "));
        Ok(await Materials.WriteOffAsync(P(Assistant), id, 2, "Broken"));

        var history = (await Materials.GetHistoryAsync(P(Assistant), id))!;
        Assert.Equal([(StockMovementKind.WriteOff, -2m, 28m, "Broken"), (StockMovementKind.Delivery, 10m, 30m, "Invoice 12"), (StockMovementKind.Opening, 20m, 20m, null)],
            history.Select(h => (h.Kind, h.Quantity, h.StockAfter, h.Reason)));
        Assert.Equal(Assistant.Id, history[0].By!.Id);

        // Stock and unit of an existing material are not taken from the form.
        Ok(await Materials.SaveAsync(Admin, new Material { Id = id, Name = "Acrylic glass", Type = "Glass", Unit = MaterialUnit.Gram, Price = 9, Stock = 500, Offered = false }));
        var changed = (await Materials.GetAsync(Admin, id))!;
        Assert.Equal(("Acrylic glass", MaterialUnit.Sheet, 9m, 28m, false), (changed.Name, changed.Unit, changed.Price, changed.Stock, changed.Offered));
        await AssertLedgerAsync();

        var types = (await F.EventsAsync()).Where(e => e.Category == EventCategory.Materials).ToList();
        Assert.Equal([EventTypes.Materials.Created, EventTypes.Materials.Delivered, EventTypes.Materials.WrittenOff, EventTypes.Materials.Changed], types.Select(e => e.Type));
        Assert.Equal(("2", "Broken"), (types[2].Details[EventDetailKeys.Quantity], types[2].Details[EventDetailKeys.BlockReason]));
    }

    [Fact]
    public async Task Invalid_input_changes_nothing()
    {
        await InitShopAsync();
        var id = await MaterialAsync("Acrylic glass 3 mm", stock: 3);

        Rejected(MaterialProblemCode.NameDuplicate, await Materials.SaveAsync(Admin, new Material { Name = "ACRYLIC GLASS 3 MM", Type = "Glass" }));
        Rejected(MaterialProblemCode.QuantityNotWhole, await Materials.SaveAsync(Admin, new Material { Name = "Other", Type = "Glass", Stock = 0.5m }));
        Rejected(MaterialProblemCode.NotFound, await Materials.SaveAsync(Admin, new Material { Id = 999, Name = "Other", Type = "Glass" }));
        Rejected(MaterialProblemCode.NotFound, await Materials.DeliverAsync(Admin, 999, 1, null));
        Rejected(MaterialProblemCode.NotFound, await Materials.DeleteAsync(Admin, 999));
        Rejected(MaterialProblemCode.ReasonRequired, await Materials.WriteOffAsync(Admin, id, 1, " "));
        Rejected(MaterialProblemCode.ReasonTooLong, await Materials.DeliverAsync(Admin, id, 1, new string('x', 201)));
        Assert.Equal([MaterialProblemCode.QuantityRequired, MaterialProblemCode.ReasonRequired],
            (await Materials.WriteOffAsync(Admin, id, 0, null)).Problems.Select(p => p.Code));
        var short_ = Assert.Single((await Materials.WriteOffAsync(Admin, id, 5, "Broken")).Problems);
        Assert.Equal((MaterialProblemCode.NotEnoughStock, 3m), (short_.Code, short_.Available));
        Assert.Equal(3m, await StockAsync(id));
        Assert.Single(await Materials.GetAllAsync(Admin));
    }

    [Fact]
    public async Task Permissions_are_checked()
    {
        await InitShopAsync();
        var id = await MaterialAsync("Acrylic glass 3 mm");
        await MaterialAsync("Finnboard 2 mm", offered: false);
        await GrantAsync(Ben, Permissions.TakeInventory);

        Rejected(MaterialProblemCode.NotAllowed, await Materials.SaveAsync(P(Assistant), new Material { Name = "Other", Type = "Glass" }));
        Rejected(MaterialProblemCode.NotAllowed, await Materials.DeliverAsync(P(Assistant), id, 1, null));
        Rejected(MaterialProblemCode.NotAllowed, await Materials.DeleteAsync(P(Assistant), id));
        Rejected(MaterialProblemCode.NotAllowed, await Materials.WriteOffAsync(P(Jdoe), id, 1, "Broken"));
        Assert.Null(await Materials.GetHistoryAsync(P(Jdoe), id));
        Assert.Null(await Materials.GetAsync(P(Ben), id));
        Assert.Equal(["Acrylic glass 3 mm"], (await Materials.GetAllAsync(P(Jdoe))).Select(m => m.Name));
        Assert.Equal(2, (await Materials.GetAllAsync(P(Assistant))).Count);
        Assert.Equal(2, (await Materials.GetAllAsync(P(Ben))).Count);
        Assert.Empty(await Materials.GetAllAsync(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    [Fact]
    public async Task Only_materials_without_use_can_be_deleted()
    {
        await InitShopAsync();
        var unused = await MaterialAsync("Unused");
        Ok(await Materials.DeliverAsync(Admin, unused, 1, null));
        var stocktaking = Ok(await Stocktakings.StartAsync(Admin));
        Ok(await Materials.DeleteAsync(Admin, unused));

        var sold = await MaterialAsync("Sold");
        await SellAsync(sold, 1);
        Rejected(MaterialProblemCode.CannotBeDeleted, await Materials.DeleteAsync(Admin, sold));

        Ok(await Stocktakings.DiscardAsync(Admin, stocktaking));
        var counted = await MaterialAsync("Counted");
        stocktaking = Ok(await Stocktakings.StartAsync(Admin));
        Ok(await Stocktakings.CountAsync(Admin, stocktaking, counted, 20));
        Rejected(MaterialProblemCode.CannotBeDeleted, await Materials.DeleteAsync(Admin, counted));
    }
}
