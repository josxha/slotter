using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Materials;

/// <summary>A stocktaking for the list, with how many materials were counted and differ.</summary>
public sealed record StocktakingSummary(int Id, DateTime StartedAt, BookingPerson? StartedBy, DateTime? CompletedAt, BookingPerson? CompletedBy,
    int Materials, int Counted, int Differences);

/// <summary>
/// Counts materials and corrects their stock. Everything needs "Take inventory". A count stores the stock of that moment; completing adds
/// the difference to the current stock, so sales between counting and completing stay correct.
/// </summary>
public sealed class StocktakingService(IDbContextFactory<ApplicationDbContext> dbFactory, PermissionStore permissions, LocalClock clock, IEventRecorder events)
{
    /// <summary>All stocktakings, newest first; null without permission.</summary>
    public async Task<List<StocktakingSummary>?> GetAllAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        if (!await MayAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Stocktakings.AsNoTracking().OrderByDescending(s => s.Id)
            .Select(s => new
            {
                s.Id, s.StartedAt, s.StartedById, s.CompletedAt, s.CompletedById, Materials = s.Lines.Count,
                Counted = s.Lines.Count(l => l.Counted != null),
                Differences = s.Lines.Count(l => l.Counted != null && l.Counted != l.StockAtCount),
            })
            .ToListAsync(ct);
        var people = await MaterialAccess.PeopleAsync(db, rows.SelectMany(r => new[] { r.StartedById, r.CompletedById }), ct);
        return rows.Select(r => new StocktakingSummary(r.Id, r.StartedAt, people.GetValueOrDefault(r.StartedById ?? ""), r.CompletedAt,
            people.GetValueOrDefault(r.CompletedById ?? ""), r.Materials, r.Counted, r.Differences)).ToList();
    }

    /// <summary>The stocktaking with its materials by name; null if it does not exist or the actor lacks permission.</summary>
    public async Task<Stocktaking?> GetAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var stocktaking = await db.Stocktakings.AsNoTracking().Include(s => s.Lines).ThenInclude(l => l.Material).FirstOrDefaultAsync(s => s.Id == id, ct);
        stocktaking?.Lines.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Material!.Name, b.Material!.Name));
        return stocktaking;
    }

    /// <summary>Starts a stocktaking of all materials.</summary>
    public async Task<MaterialResult> StartAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        if (!await MayAsync(actor, ct))
        {
            return MaterialResult.Fail(MaterialProblemCode.NotAllowed);
        }

        Stocktaking stocktaking;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (await db.Stocktakings.AnyAsync(s => s.CompletedAt == null, ct))
            {
                return MaterialResult.Fail(MaterialProblemCode.StocktakingOpen);
            }

            var ids = await db.Materials.Select(m => m.Id).ToListAsync(ct);
            if (ids.Count == 0)
            {
                return MaterialResult.Fail(MaterialProblemCode.NoMaterials);
            }

            stocktaking = new Stocktaking
            {
                StartedAt = clock.UtcNow, StartedById = actor.UserId(), Lines = ids.Select(id => new StocktakingLine { MaterialId = id }).ToList(),
            };
            db.Stocktakings.Add(stocktaking);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Materials.StocktakingStarted, stocktaking, null, ct);
        return MaterialResult.Ok(stocktaking.Id);
    }

    /// <summary>Stores the counted quantity with the stock of this moment; null removes the count. The stock stays unchanged.</summary>
    public async Task<MaterialResult> CountAsync(ClaimsPrincipal actor, int id, int materialId, decimal? counted, CancellationToken ct = default)
    {
        if (!await MayAsync(actor, ct))
        {
            return MaterialResult.Fail(MaterialProblemCode.NotAllowed);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var (stocktaking, problem) = await OpenAsync(db, id, ct);
        if (problem is not null)
        {
            return problem;
        }

        if (stocktaking!.Lines.FirstOrDefault(l => l.MaterialId == materialId) is not { } line)
        {
            return MaterialResult.Fail(MaterialProblemCode.NotFound);
        }

        if (counted is { } quantity && MaterialRules.CheckQuantity(quantity, line.Material!.Unit, allowZero: true) is { } invalid)
        {
            return MaterialResult.Fail(invalid);
        }

        line.Counted = counted;
        line.StockAtCount = counted is null ? null : line.Material!.Stock;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return MaterialResult.Ok(id);
    }

    /// <summary>
    /// Adds the differences to the current stocks and closes the stocktaking. If a stock would become invalid, no stock changes and the
    /// counts of those materials are removed, so they are counted anew.
    /// </summary>
    public async Task<MaterialResult> CompleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayAsync(actor, ct))
        {
            return MaterialResult.Fail(MaterialProblemCode.NotAllowed);
        }

        Stocktaking? stocktaking;
        int corrected;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            (stocktaking, var problem) = await OpenAsync(db, id, ct);
            if (problem is not null)
            {
                return problem;
            }

            if (stocktaking!.Lines.All(l => l.Counted is null))
            {
                return MaterialResult.Fail(MaterialProblemCode.NothingCounted);
            }

            var changed = stocktaking.Lines.Where(l => l.Difference is not (null or 0)).ToList();
            var again = changed.Where(l => l.Material!.Stock + l.Difference is < 0 or > MaterialRules.MaxQuantity).ToList();
            if (again.Count > 0)
            {
                again.ForEach(l => (l.Counted, l.StockAtCount) = (null, null));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return new MaterialResult(again.Select(l => new MaterialProblem(MaterialProblemCode.CountAgain, MaterialName: l.Material!.Name)).ToList());
            }

            foreach (var line in changed)
            {
                var (movement, _) = StockLedger.Apply(line.Material!, line.Difference!.Value,
                    new StockChange(StockMovementKind.Stocktaking, clock.UtcNow, actor.UserId(), StocktakingId: id));
                db.StockMovements.Add(movement!);
            }

            corrected = changed.Count;
            stocktaking.CompletedAt = clock.UtcNow;
            stocktaking.CompletedById = actor.UserId();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Materials.StocktakingCompleted, stocktaking,
            new Dictionary<string, string> { [EventDetailKeys.Count] = corrected.ToString(CultureInfo.InvariantCulture) }, ct);
        return MaterialResult.Ok(id);
    }

    /// <summary>Deletes an open stocktaking with its counts; the stock stays unchanged.</summary>
    public async Task<MaterialResult> DiscardAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayAsync(actor, ct))
        {
            return MaterialResult.Fail(MaterialProblemCode.NotAllowed);
        }

        Stocktaking? stocktaking;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            (stocktaking, var problem) = await OpenAsync(db, id, ct);
            if (problem is not null)
            {
                return problem;
            }

            db.Stocktakings.Remove(stocktaking!);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Materials.StocktakingDiscarded, stocktaking!, null, ct);
        return MaterialResult.Ok(id);
    }

    private static async Task<(Stocktaking? Stocktaking, MaterialResult? Problem)> OpenAsync(ApplicationDbContext db, int id, CancellationToken ct)
    {
        var stocktaking = await db.Stocktakings.Include(s => s.Lines).ThenInclude(l => l.Material).FirstOrDefaultAsync(s => s.Id == id, ct);
        return stocktaking is null ? (null, MaterialResult.Fail(MaterialProblemCode.NotFound))
            : stocktaking.CompletedAt is not null ? (null, MaterialResult.Fail(MaterialProblemCode.StocktakingCompleted))
            : (stocktaking, null);
    }

    private Task<bool> MayAsync(ClaimsPrincipal actor, CancellationToken ct) => permissions.MayAsync(actor, ct, Permissions.TakeInventory);

    private Task RecordAsync(ClaimsPrincipal actor, string type, Stocktaking stocktaking, Dictionary<string, string>? details, CancellationToken ct) =>
        MaterialEvents.RecordAsync(events, actor, type, new EventSubject(SubjectTypes.Stocktaking, MaterialEvents.Id(stocktaking.Id),
            clock.ToLocal(stocktaking.StartedAt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), details, ct);
}
