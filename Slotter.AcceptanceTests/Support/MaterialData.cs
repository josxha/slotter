using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Materials;

namespace Slotter.AcceptanceTests.Support;

/// <summary>Arranges and reads materials through the app's services. "assistant" is a user who may sell materials.</summary>
public sealed class MaterialData(SlotterDriver driver)
{
    public const string Seller = "assistant";

    private readonly Dictionary<string, int> _ids = [];

    public int Id(string name) => _ids.TryGetValue(name, out var id) ? id : throw new InvalidOperationException($"Material \"{name}\" was not created by a step.");

    public static decimal Number(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);

    public async Task<int> CreateAsync(string name, decimal stock, decimal price = 8.50m, bool offered = true)
    {
        var result = await SaveAsync(new Material { Name = name, Type = "Sheets", Unit = MaterialUnit.Sheet, Price = price, Stock = stock, Offered = offered });
        Assert.True(result.Succeeded, $"Create {name}: {string.Join(", ", result.Problems)}");
        return result.Id!.Value;
    }

    public async Task<MaterialResult> SaveAsync(Material material, ClaimsPrincipal? actor = null)
    {
        actor ??= await driver.AdministratorAsync();
        var result = await driver.WithAsync<MaterialService, MaterialResult>(s => s.SaveAsync(actor, material));
        if (result.Succeeded)
        {
            _ids[material.Name] = result.Id!.Value;
        }

        return result;
    }

    /// <summary>The account <paramref name="userName"/>; created on first use, "assistant" with "Sell materials", others without permission.</summary>
    public async Task<ClaimsPrincipal> UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, userName == Seller ? [Permissions.SellMaterials] : [], act: false);
        }

        return driver.Principal(userName);
    }

    public async Task<MaterialResult> SellAsync(string seller, IEnumerable<(string Material, decimal Quantity)> lines, string? buyer = null,
        decimal? shownPrice = null)
    {
        if (buyer is not null)
        {
            await UserAsync(buyer);
        }

        return await RecordAsync(seller, new MaterialSaleInput(MaterialSaleKind.Sale, Lines(lines, shownPrice), buyer is null ? null : driver.User(buyer).Id));
    }

    public Task<MaterialResult> UseAsync(string user, string material, decimal quantity, string? purpose) =>
        RecordAsync(user, new MaterialSaleInput(MaterialSaleKind.InternalUse, Lines([(material, quantity)]), Purpose: purpose));

    private async Task<MaterialResult> RecordAsync(string seller, MaterialSaleInput input)
    {
        var actor = await UserAsync(seller);
        return await driver.WithAsync<MaterialSaleService, MaterialResult>(s => s.SellAsync(actor, input));
    }

    private List<MaterialSaleLineInput> Lines(IEnumerable<(string Material, decimal Quantity)> lines, decimal? shownPrice = null) =>
        lines.Select(l => new MaterialSaleLineInput(Id(l.Material), l.Quantity, shownPrice)).ToList();

    public async Task<Material?> FindAsync(string name)
    {
        await using var db = await driver.DbAsync();
        return await db.Materials.AsNoTracking().FirstOrDefaultAsync(m => m.NormalizedName == name.ToUpperInvariant());
    }

    public async Task<MaterialSales> SalesAsync()
    {
        var admin = await driver.AdministratorAsync();
        return (await driver.WithAsync<MaterialSaleService, MaterialSales?>(s => s.GetAllAsync(admin, null, null)))!;
    }
}
