using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Materials;

/// <param name="ShownPrice">Price per unit the seller saw; a sale is rejected if it changed. Null skips the check.</param>
public sealed record MaterialSaleLineInput(int MaterialId, decimal Quantity, decimal? ShownPrice = null);

/// <param name="BuyerId">Ignored for internal use.</param>
/// <param name="Purpose">Ignored for a sale.</param>
public sealed record MaterialSaleInput(MaterialSaleKind Kind, IReadOnlyList<MaterialSaleLineInput> Lines, string? BuyerId = null, string? Purpose = null);

/// <summary>A sale with the names of its users; null for deleted accounts and, for <paramref name="Buyer"/>, if none was given.</summary>
public sealed record MaterialSaleSummary(MaterialSale Sale, BookingPerson? SoldBy, BookingPerson? Buyer, BookingPerson? CancelledBy)
{
    public bool Cancelled => Sale.CancelledAt is not null;
}

/// <summary>All sales of a period, newest first, with the sums of those not cancelled.</summary>
public sealed record MaterialSales(IReadOnlyList<MaterialSaleSummary> Items)
{
    public decimal Revenue => Items.Where(i => !i.Cancelled).Sum(i => i.Sale.Total);

    /// <summary>Value of internal use at the prices of that time.</summary>
    public decimal InternalUseValue => Items.Where(i => !i.Cancelled && i.Sale.Kind == MaterialSaleKind.InternalUse).Sum(i => i.Sale.Value);
}

/// <summary>Sales and internal use of materials. Everything but the own purchases needs "Sell materials".</summary>
public sealed class MaterialSaleService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events,
    IOptions<AppOptions> app)
{
    /// <summary>Records a sale or internal use and reduces the stock of all its materials, or of none if there is a problem.</summary>
    public async Task<MaterialResult> SellAsync(ClaimsPrincipal actor, MaterialSaleInput input, CancellationToken ct = default)
    {
        if (!await MaySellAsync(actor, ct))
        {
            return MaterialResult.Fail(MaterialProblemCode.NotAllowed);
        }

        var isSale = input.Kind == MaterialSaleKind.Sale;
        var sale = new MaterialSale
        {
            Kind = input.Kind,
            SoldAt = clock.UtcNow,
            SoldById = actor.UserId(),
            BuyerId = isSale && !string.IsNullOrEmpty(input.BuyerId) ? input.BuyerId : null,
            Purpose = isSale || string.IsNullOrWhiteSpace(input.Purpose) ? null : input.Purpose.Trim(),
        };
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var ids = input.Lines.Select(l => l.MaterialId).ToList();
            var materials = await db.Materials.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct);
            var problems = CheckLines(input.Lines, materials, isSale);
            if (sale.Purpose?.Length > MaterialSale.PurposeMaxLength)
            {
                problems.Add(new MaterialProblem(MaterialProblemCode.PurposeTooLong, MaterialFields.Purpose));
            }

            if (sale.BuyerId is { } buyerId && !await db.Users.AnyAsync(u => u.Id == buyerId && !u.IsDeactivated, ct))
            {
                problems.Add(new MaterialProblem(MaterialProblemCode.BuyerNotFound, MaterialFields.Buyer));
            }

            var movements = new List<StockMovement>();
            var change = new StockChange(isSale ? StockMovementKind.Sale : StockMovementKind.InternalUse, sale.SoldAt, sale.SoldById);
            for (var row = 0; problems.All(p => p.Code == MaterialProblemCode.NotEnoughStock) && row < input.Lines.Count; row++)
            {
                var line = input.Lines[row];
                var material = materials[line.MaterialId];
                var (movement, problem) = StockLedger.Apply(material, -line.Quantity, change);
                if (problem is not null)
                {
                    problems.Add(problem with { Row = row });
                    continue;
                }

                movements.Add(movement!);
                sale.Lines.Add(new MaterialSaleLine
                {
                    MaterialId = material.Id,
                    MaterialName = material.Name,
                    Unit = material.Unit,
                    Quantity = line.Quantity,
                    UnitPrice = material.Price,
                });
            }

            if (problems.Count > 0)
            {
                return new MaterialResult(problems);
            }

            db.MaterialSales.Add(sale);
            await db.SaveChangesAsync(ct);
            movements.ForEach(m => m.SaleId = sale.Id);
            db.StockMovements.AddRange(movements);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, isSale ? EventTypes.Materials.Sold : EventTypes.Materials.UsedInternally, sale, ct);
        return MaterialResult.Ok(sale.Id);
    }

    /// <summary>Problems of the lines that do not depend on the stock.</summary>
    private static List<MaterialProblem> CheckLines(IReadOnlyList<MaterialSaleLineInput> lines, Dictionary<int, Material> materials, bool isSale)
    {
        if (lines.Count == 0)
        {
            return [new MaterialProblem(MaterialProblemCode.NoMaterial)];
        }

        var problems = new List<MaterialProblem>();
        for (var row = 0; row < lines.Count; row++)
        {
            var line = lines[row];
            if (!materials.TryGetValue(line.MaterialId, out var material))
            {
                problems.Add(new MaterialProblem(MaterialProblemCode.MaterialRequired, MaterialFields.Material, row));
                continue;
            }

            if (!material.Offered)
            {
                problems.Add(new MaterialProblem(MaterialProblemCode.NotOffered, MaterialFields.Material, row));
            }

            if (lines.Take(row).Any(l => l.MaterialId == line.MaterialId))
            {
                problems.Add(new MaterialProblem(MaterialProblemCode.MaterialTwice, MaterialFields.Material, row));
            }

            // Internal use collects no money, so its price does not matter to the user.
            if (isSale && line.ShownPrice is { } shown && shown != material.Price)
            {
                problems.Add(new MaterialProblem(MaterialProblemCode.PriceChanged, MaterialFields.Price, row));
            }

            if (MaterialRules.CheckQuantity(line.Quantity, material.Unit, row: row) is { } invalid)
            {
                problems.Add(invalid);
            }
        }

        return problems;
    }

    /// <summary>Cancels a sale or internal use and returns its quantities to the stock.</summary>
    public async Task<MaterialResult> CancelAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MaySellAsync(actor, ct))
        {
            return MaterialResult.Fail(MaterialProblemCode.NotAllowed);
        }

        MaterialSale? sale;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            sale = await db.MaterialSales.Include(s => s.Lines).FirstOrDefaultAsync(s => s.Id == id, ct);
            if (sale is null)
            {
                return MaterialResult.Fail(MaterialProblemCode.NotFound);
            }

            if (sale.CancelledAt is not null)
            {
                return MaterialResult.Fail(MaterialProblemCode.AlreadyCancelled);
            }

            sale.CancelledAt = clock.UtcNow;
            sale.CancelledById = actor.UserId();
            var ids = sale.Lines.Select(l => l.MaterialId).ToList();
            var materials = await db.Materials.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct);
            foreach (var line in sale.Lines)
            {
                var (movement, problem) = StockLedger.Apply(materials[line.MaterialId], line.Quantity,
                    new StockChange(StockMovementKind.Cancellation, clock.UtcNow, actor.UserId()));
                if (problem is not null)
                {
                    return MaterialResult.Fail(problem);
                }

                movement!.SaleId = id;
                db.StockMovements.Add(movement);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Materials.SaleCancelled, sale, ct);
        return MaterialResult.Ok(id);
    }

    /// <summary>
    /// Sales and internal use, cancelled ones included, from the local day <paramref name="from"/> to <paramref name="to"/> (inclusive,
    /// null = open); null without permission.
    /// </summary>
    public async Task<MaterialSales?> GetAllAsync(ClaimsPrincipal actor, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        if (!await MaySellAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = db.MaterialSales.AsNoTracking();
        if (from is { } first)
        {
            var start = DataCleanup.DataCleanupRules.UtcStart(first, clock.Zone);
            query = query.Where(s => s.SoldAt >= start);
        }

        // The last possible date has no next day; nothing is later anyway.
        if (to is { } last && last < DateOnly.MaxValue)
        {
            var end = DataCleanup.DataCleanupRules.UtcStart(last.AddDays(1), clock.Zone);
            query = query.Where(s => s.SoldAt < end);
        }

        return new MaterialSales(await SummariesAsync(db, query, ct));
    }

    /// <summary>The purchases of <paramref name="actor"/>, newest first, without the seller.</summary>
    public async Task<List<MaterialSale>> GetMineAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        if (actor.UserId() is not { Length: > 0 } userId)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.MaterialSales.AsNoTracking().Include(s => s.Lines).Where(s => s.BuyerId == userId).OrderByDescending(s => s.Id).ToListAsync(ct);
    }

    /// <summary>Active accounts for the buyer field; empty without permission.</summary>
    public async Task<List<BookingPerson>> SearchBuyersAsync(ClaimsPrincipal actor, string? term, CancellationToken ct = default)
    {
        if (UserSearch.NormalizeTerm(term) is not { } normalized || !await MaySellAsync(actor, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await UserSearch.ActivePeopleAsync(db, normalized, ct);
    }

    private static async Task<List<MaterialSaleSummary>> SummariesAsync(ApplicationDbContext db, IQueryable<MaterialSale> query, CancellationToken ct)
    {
        var sales = await query.Include(s => s.Lines).OrderByDescending(s => s.Id).ToListAsync(ct);
        var people = await MaterialAccess.PeopleAsync(db, sales.SelectMany(s => new[] { s.SoldById, s.BuyerId, s.CancelledById }), ct);
        return sales.Select(s => new MaterialSaleSummary(s, Person(s.SoldById), Person(s.BuyerId), Person(s.CancelledById))).ToList();

        BookingPerson? Person(string? id) => people.GetValueOrDefault(id ?? "");
    }

    private Task<bool> MaySellAsync(ClaimsPrincipal actor, CancellationToken ct) => permissions.MayAsync(actor, ct, Permissions.SellMaterials);

    /// <summary>Buyer and purpose are left out: anonymizing a sale would not remove them from the event log.</summary>
    private Task RecordAsync(ClaimsPrincipal actor, string type, MaterialSale sale, CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        if (sale.Kind == MaterialSaleKind.Sale)
        {
            details[EventDetailKeys.Total] = $"{sale.Total.ToString("0.00", CultureInfo.InvariantCulture)} {app.Value.Currency}";
        }

        return MaterialEvents.RecordAsync(events, actor, type,
            new EventSubject(SubjectTypes.MaterialSale, MaterialEvents.Id(sale.Id), MaterialEvents.Lines(sale.Lines)), details, ct);
    }
}
