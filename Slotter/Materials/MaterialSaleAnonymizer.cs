using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Materials;

/// <summary>Removes users and purposes from old sales (data cleanup). Materials, prices, stock and stock history stay.</summary>
public static class MaterialSaleAnonymizer
{
    /// <summary>Sales that still hold personal data.</summary>
    public static IQueryable<MaterialSale> WithPersonalData(ApplicationDbContext db, IQueryable<MaterialSale> sales) =>
        sales.Where(s => s.SoldById != null || s.BuyerId != null || s.CancelledById != null || s.Purpose != null
                         || db.StockMovements.Any(m => m.SaleId == s.Id && m.ById != null));

    /// <summary>Anonymizes the sales that still hold personal data; returns their number. Call inside a transaction.</summary>
    public static async Task<int> AnonymizeAsync(ApplicationDbContext db, IQueryable<MaterialSale> sales, CancellationToken ct)
    {
        var ids = await WithPersonalData(db, sales).Select(s => s.Id).ToListAsync(ct);
        await RemoveActorsAsync(db, ids, ct);
        await db.MaterialSales.Where(s => ids.Contains(s.Id)).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.SoldById, (string?)null)
            .SetProperty(x => x.BuyerId, (string?)null)
            .SetProperty(x => x.CancelledById, (string?)null)
            .SetProperty(x => x.Purpose, (string?)null), ct);
        return ids.Count;
    }

    /// <summary>Deletes the sales; their stock movements stay without the sale and its users. Call inside a transaction.</summary>
    public static async Task<int> DeleteAsync(ApplicationDbContext db, IQueryable<MaterialSale> sales, CancellationToken ct)
    {
        var ids = await sales.Select(s => s.Id).ToListAsync(ct);
        await RemoveActorsAsync(db, ids, ct);
        return await db.MaterialSales.Where(s => ids.Contains(s.Id)).ExecuteDeleteAsync(ct);
    }

    private static Task RemoveActorsAsync(ApplicationDbContext db, List<int> saleIds, CancellationToken ct) =>
        db.StockMovements.Where(m => m.SaleId != null && saleIds.Contains(m.SaleId.Value))
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.ById, (string?)null), ct);
}

/// <summary>
/// Sales always stay when an account is deleted, also with "delete owned data": revenue and stock depend on them. Foreign keys set the
/// account to null; the purpose the account entered for internal use goes too.
/// </summary>
public sealed class MaterialSaleDeletionParticipant : IUserDeletionParticipant
{
    public Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct) =>
        db.MaterialSales.Where(s => s.SoldById == user.Id && s.Purpose != null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Purpose, (string?)null), ct);
}
