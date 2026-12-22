using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Materials;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Materials;

/// <summary>"assistant" may also sell materials; "admin" holds every permission, the other users no material permission.</summary>
public abstract class MaterialTestBase : BookingTestBase
{
    protected MaterialService Materials => Scope.ServiceProvider.GetRequiredService<MaterialService>();

    protected MaterialSaleService Sales => Scope.ServiceProvider.GetRequiredService<MaterialSaleService>();

    protected StocktakingService Stocktakings => Scope.ServiceProvider.GetRequiredService<StocktakingService>();

    protected async Task InitShopAsync()
    {
        await InitAsync();
        await GrantAsync(Assistant, Permissions.SellMaterials);
    }

    protected async Task GrantAsync(ApplicationUser user, params string[] permissions)
    {
        var role = await F.Roles(Scope).SaveAsync(Admin, null, "Shop " + Guid.NewGuid().ToString("N"), permissions);
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, role.Id!, user.Id)).Succeeded);
    }

    protected async Task<int> MaterialAsync(string name, decimal stock = 20, decimal price = 8.50m, MaterialUnit unit = MaterialUnit.Sheet, bool offered = true) =>
        Ok(await Materials.SaveAsync(Admin, new Material { Name = name, Type = "Sheets", Unit = unit, Price = price, Stock = stock, Offered = offered }));

    protected async Task<int> SellAsync(int material, decimal quantity, ApplicationUser? buyer = null) =>
        Ok(await Sales.SellAsync(P(Assistant), new MaterialSaleInput(MaterialSaleKind.Sale, [new(material, quantity)], buyer?.Id)));

    protected async Task<int> UseAsync(int material, decimal quantity, string? purpose = null) =>
        Ok(await Sales.SellAsync(P(Assistant), new MaterialSaleInput(MaterialSaleKind.InternalUse, [new(material, quantity)], Purpose: purpose)));

    protected static int Ok(MaterialResult result)
    {
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    protected static void Rejected(MaterialProblemCode code, MaterialResult result) => Assert.Equal(code, Assert.Single(result.Problems).Code);

    protected async Task<decimal> StockAsync(int id) => (await Materials.GetAsync(Admin, id))!.Stock;

    protected async Task<ApplicationDbContext> DbAsync() =>
        await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();

    /// <summary>The stock equals the sum of all movements, for every material.</summary>
    protected async Task AssertLedgerAsync()
    {
        await using var db = await DbAsync();
        var sums = await db.StockMovements.GroupBy(m => m.MaterialId).ToDictionaryAsync(g => g.Key, g => g.Sum(m => m.Quantity));
        Assert.All(await db.Materials.ToListAsync(), m => Assert.Equal(m.Stock, sums.GetValueOrDefault(m.Id)));
    }
}
