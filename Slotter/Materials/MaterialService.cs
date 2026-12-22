using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Materials;

/// <summary>A stock change for the history. <paramref name="By"/> is null for a deleted account.</summary>
public sealed record StockHistoryEntry(long Id, StockMovementKind Kind, decimal Quantity, decimal StockAfter, DateTime At, BookingPerson? By, string? Reason);

/// <summary>
/// Materials, their stock, deliveries and write-offs. Changes need "Manage materials", write-offs "Sell materials". Writes check and save
/// in one transaction under the <see cref="WriteLock"/>, so parallel sales cannot make a stock negative.
/// </summary>
public sealed class MaterialService(IDbContextFactory<ApplicationDbContext> dbFactory, PermissionStore permissions, LocalClock clock, IEventRecorder events)
{
    /// <summary>Materials by name; those not offered only for holders of a material permission. Empty for anonymous users.</summary>
    public async Task<List<Material>> GetAllAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(actor.UserId()))
        {
            return [];
        }

        var all = await permissions.MayAsync(actor, ct, Permissions.ManageMaterials, Permissions.SellMaterials, Permissions.TakeInventory);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var materials = await db.Materials.AsNoTracking().Where(m => all || m.Offered).ToListAsync(ct);
        return materials.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>The material for holders of "Manage materials" or "Sell materials"; null otherwise or if it does not exist.</summary>
    public async Task<Material?> GetAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await permissions.MayAsync(actor, ct, Permissions.ManageMaterials, Permissions.SellMaterials))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Materials.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id, ct);
    }

    /// <summary>
    /// Creates (<see cref="Material.Id"/> = 0) or changes a material. <see cref="Material.Stock"/> is the opening stock of a new material;
    /// for an existing one stock and unit are ignored.
    /// </summary>
    public async Task<MaterialResult> SaveAsync(ClaimsPrincipal actor, Material input, CancellationToken ct = default)
    {
        if (!await permissions.MayAsync(actor, ct, Permissions.ManageMaterials))
        {
            return MaterialResult.Fail(MaterialProblemCode.NotAllowed);
        }

        var problems = MaterialRules.NormalizeAndValidate(input);
        if (input.Id == 0 && MaterialRules.CheckQuantity(input.Stock, input.Unit, allowZero: true) is { } invalid)
        {
            problems.Add(invalid);
        }

        if (problems.Count > 0)
        {
            return new MaterialResult(problems);
        }

        Material? entity;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (await db.Materials.AnyAsync(m => m.NormalizedName == input.NormalizedName && m.Id != input.Id, ct))
            {
                return MaterialResult.Fail(MaterialProblemCode.NameDuplicate, MaterialFields.Name);
            }

            if (input.Id == 0)
            {
                entity = new Material { Unit = input.Unit };
                db.Materials.Add(entity);
            }
            else
            {
                entity = await db.Materials.FirstOrDefaultAsync(m => m.Id == input.Id, ct);
                if (entity is null)
                {
                    return MaterialResult.Fail(MaterialProblemCode.NotFound);
                }
            }

            entity.Name = input.Name;
            entity.NormalizedName = input.NormalizedName;
            entity.Type = input.Type;
            entity.Description = input.Description;
            entity.Price = input.Price;
            entity.Offered = input.Offered;
            await db.SaveChangesAsync(ct);
            if (input.Id == 0 && input.Stock > 0)
            {
                db.StockMovements.Add(StockLedger.Apply(entity, input.Stock, new StockChange(StockMovementKind.Opening, clock.UtcNow, actor.UserId())).Movement!);
                await db.SaveChangesAsync(ct);
            }

            await tx.CommitAsync(ct);
        }

        await MaterialEvents.RecordAsync(events, actor, input.Id == 0 ? EventTypes.Materials.Created : EventTypes.Materials.Changed,
            MaterialEvents.Subject(entity), null, ct);
        return MaterialResult.Ok(entity.Id);
    }

    /// <summary>Deletes a material that was never sold, used, written off or counted; an uncounted line of an open stocktaking goes with it.</summary>
    public async Task<MaterialResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await permissions.MayAsync(actor, ct, Permissions.ManageMaterials))
        {
            return MaterialResult.Fail(MaterialProblemCode.NotAllowed);
        }

        Material? material;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            material = await db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct);
            if (material is null)
            {
                return MaterialResult.Fail(MaterialProblemCode.NotFound);
            }

            if (await db.StockMovements.AnyAsync(m => m.MaterialId == id && m.Kind != StockMovementKind.Opening && m.Kind != StockMovementKind.Delivery, ct)
                || await db.MaterialSaleLines.AnyAsync(l => l.MaterialId == id, ct)
                || await db.StocktakingLines.AnyAsync(l => l.MaterialId == id && l.Counted != null, ct))
            {
                return MaterialResult.Fail(MaterialProblemCode.CannotBeDeleted);
            }

            // Only lines without a count are left; the material leaves the open stocktaking.
            await db.StocktakingLines.Where(l => l.MaterialId == id).ExecuteDeleteAsync(ct);
            db.Materials.Remove(material);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await MaterialEvents.RecordAsync(events, actor, EventTypes.Materials.Deleted, MaterialEvents.Subject(material), null, ct);
        return MaterialResult.Ok(id);
    }

    /// <summary>Adds a delivered quantity; needs "Manage materials".</summary>
    public Task<MaterialResult> DeliverAsync(ClaimsPrincipal actor, int id, decimal quantity, string? note, CancellationToken ct = default) =>
        ChangeStockAsync(actor, id, quantity, note, StockMovementKind.Delivery, ct);

    /// <summary>Removes a lost, broken or wasted quantity; needs "Sell materials" and a reason.</summary>
    public Task<MaterialResult> WriteOffAsync(ClaimsPrincipal actor, int id, decimal quantity, string? reason, CancellationToken ct = default) =>
        ChangeStockAsync(actor, id, quantity, reason, StockMovementKind.WriteOff, ct);

    private async Task<MaterialResult> ChangeStockAsync(ClaimsPrincipal actor, int id, decimal quantity, string? reason, StockMovementKind kind,
        CancellationToken ct)
    {
        var delivery = kind == StockMovementKind.Delivery;
        if (!await permissions.MayAsync(actor, ct, delivery ? Permissions.ManageMaterials : Permissions.SellMaterials))
        {
            return MaterialResult.Fail(MaterialProblemCode.NotAllowed);
        }

        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        Material? material;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            material = await db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct);
            if (material is null)
            {
                return MaterialResult.Fail(MaterialProblemCode.NotFound);
            }

            var problems = new List<MaterialProblem>();
            if (MaterialRules.CheckQuantity(quantity, material.Unit) is { } invalid)
            {
                problems.Add(invalid);
            }

            if (reason is null && !delivery)
            {
                problems.Add(new MaterialProblem(MaterialProblemCode.ReasonRequired, MaterialFields.Reason));
            }
            else if (reason?.Length > StockMovement.ReasonMaxLength)
            {
                problems.Add(new MaterialProblem(MaterialProblemCode.ReasonTooLong, MaterialFields.Reason));
            }

            if (problems.Count > 0)
            {
                return new MaterialResult(problems);
            }

            var (movement, problem) = StockLedger.Apply(material, delivery ? quantity : -quantity, new StockChange(kind, clock.UtcNow, actor.UserId(), reason));
            if (problem is not null)
            {
                return MaterialResult.Fail(problem);
            }

            db.StockMovements.Add(movement!);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var details = new Dictionary<string, string> { [EventDetailKeys.Quantity] = MaterialEvents.Quantity(quantity, material.Unit).TrimEnd() };
        if (reason is not null)
        {
            details[EventDetailKeys.BlockReason] = reason;
        }

        await MaterialEvents.RecordAsync(events, actor, delivery ? EventTypes.Materials.Delivered : EventTypes.Materials.WrittenOff,
            MaterialEvents.Subject(material), details, ct);
        return MaterialResult.Ok(id);
    }

    /// <summary>Stock changes, newest first, for holders of "Manage materials" or "Sell materials"; null otherwise.</summary>
    public async Task<List<StockHistoryEntry>?> GetHistoryAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await permissions.MayAsync(actor, ct, Permissions.ManageMaterials, Permissions.SellMaterials))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        // The purpose of internal use is stored only on the sale, so anonymizing it there is enough.
        var rows = await db.StockMovements.AsNoTracking().Where(m => m.MaterialId == id).OrderByDescending(m => m.Id)
            .Select(m => new { Movement = m, Purpose = db.MaterialSales.Where(s => s.Id == m.SaleId).Select(s => s.Purpose).FirstOrDefault() })
            .ToListAsync(ct);
        var people = await MaterialAccess.PeopleAsync(db, rows.Select(r => r.Movement.ById), ct);
        return rows.Select(r => new StockHistoryEntry(r.Movement.Id, r.Movement.Kind, r.Movement.Quantity, r.Movement.StockAfter, r.Movement.At,
            people.GetValueOrDefault(r.Movement.ById ?? ""), r.Movement.Reason ?? r.Purpose)).ToList();
    }
}
