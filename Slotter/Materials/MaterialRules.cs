namespace Slotter.Materials;

/// <summary>Reason a change is rejected. UI text from resx <c>Material_Problem_{name}</c>.</summary>
public enum MaterialProblemCode
{
    NotAllowed,
    NotFound,
    NameRequired,
    NameTooLong,
    NameDuplicate,
    TypeRequired,
    TypeTooLong,
    DescriptionTooLong,
    PriceInvalid,
    QuantityRequired,
    QuantityNotWhole,
    QuantityTooPrecise,
    QuantityTooLarge,
    NotEnoughStock,
    ReasonRequired,
    ReasonTooLong,
    PurposeTooLong,
    CannotBeDeleted,
    NoMaterial,
    MaterialRequired,
    MaterialTwice,
    PriceChanged,
    NotOffered,
    BuyerNotFound,
    AlreadyCancelled,
    StocktakingOpen,
    StocktakingCompleted,
    NoMaterials,
    NothingCounted,
    CountAgain,
}

public static class MaterialFields
{
    public const string General = "";
    public const string Name = "Name";
    public const string Type = "Type";
    public const string Description = "Description";
    public const string Price = "Price";
    public const string Quantity = "Quantity";
    public const string Material = "Material";
    public const string Reason = "Reason";
    public const string Purpose = "Purpose";
    public const string Buyer = "Buyer";
}

/// <param name="Row">Index of the sale line the problem belongs to.</param>
/// <param name="Available">Stock for <see cref="MaterialProblemCode.NotEnoughStock"/>, in <paramref name="Unit"/>.</param>
/// <param name="MaterialName">Set for <see cref="MaterialProblemCode.CountAgain"/>.</param>
public sealed record MaterialProblem(MaterialProblemCode Code, string Field = MaterialFields.General, int? Row = null,
    decimal? Available = null, MaterialUnit? Unit = null, string? MaterialName = null);

/// <summary>Problems (nothing changed) or the id of the changed record.</summary>
public sealed record MaterialResult(IReadOnlyList<MaterialProblem> Problems, int? Id = null)
{
    public bool Succeeded => Problems.Count == 0;

    public static MaterialResult Ok(int id) => new([], id);

    public static MaterialResult Fail(MaterialProblemCode code, string field = MaterialFields.General) => new([new MaterialProblem(code, field)]);

    public static MaterialResult Fail(MaterialProblem problem) => new([problem]);
}

/// <summary>Values and quantities of materials, free of EF Core.</summary>
public static class MaterialRules
{
    public const decimal MaxPrice = 99_999.99m;
    public const decimal MaxQuantity = 999_999.999m;

    /// <summary>Whether quantities of <paramref name="unit"/> are whole numbers.</summary>
    public static bool IsCounted(MaterialUnit unit) => unit is MaterialUnit.Piece or MaterialUnit.Sheet;

    public static decimal Amount(decimal quantity, decimal unitPrice) => Math.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);

    /// <summary>Trims the texts of <paramref name="input"/>, sets the normalized name and returns the problems.</summary>
    public static List<MaterialProblem> NormalizeAndValidate(Material input)
    {
        input.Name = input.Name.Trim();
        input.NormalizedName = input.Name.ToUpperInvariant();
        input.Type = input.Type.Trim();
        input.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        var problems = new List<MaterialProblem>();
        Check(input.Name.Length == 0, MaterialProblemCode.NameRequired, MaterialFields.Name);
        Check(input.Name.Length > Material.NameMaxLength, MaterialProblemCode.NameTooLong, MaterialFields.Name);
        Check(input.Type.Length == 0, MaterialProblemCode.TypeRequired, MaterialFields.Type);
        Check(input.Type.Length > Material.TypeMaxLength, MaterialProblemCode.TypeTooLong, MaterialFields.Type);
        Check(input.Description?.Length > Material.DescriptionMaxLength, MaterialProblemCode.DescriptionTooLong, MaterialFields.Description);
        Check(input.Price is < 0 or > MaxPrice || decimal.Round(input.Price, 2) != input.Price, MaterialProblemCode.PriceInvalid, MaterialFields.Price);
        return problems;

        void Check(bool failed, MaterialProblemCode code, string field)
        {
            if (failed)
            {
                problems.Add(new MaterialProblem(code, field));
            }
        }
    }

    /// <summary>Problem of a quantity to sell, deliver, write off (greater than 0) or, with <paramref name="allowZero"/>, to count.</summary>
    public static MaterialProblem? CheckQuantity(decimal quantity, MaterialUnit unit, bool allowZero = false, int? row = null)
    {
        MaterialProblemCode? code =
            quantity < 0 || (quantity == 0 && !allowZero) ? MaterialProblemCode.QuantityRequired
            : quantity > MaxQuantity ? MaterialProblemCode.QuantityTooLarge
            : IsCounted(unit) && decimal.Truncate(quantity) != quantity ? MaterialProblemCode.QuantityNotWhole
            : decimal.Round(quantity, 3) != quantity ? MaterialProblemCode.QuantityTooPrecise
            : null;
        return code is { } c ? new MaterialProblem(c, MaterialFields.Quantity, row) : null;
    }
}

/// <summary>Who changes a stock, when and why.</summary>
public sealed record StockChange(StockMovementKind Kind, DateTime At, string? ById, string? Reason = null, int? StocktakingId = null);

/// <summary>The only place that changes <see cref="Material.Stock"/>: the stock and its movement always change together.</summary>
public static class StockLedger
{
    /// <summary>
    /// Adds the signed <paramref name="quantity"/> to the stock of <paramref name="material"/> and returns the movement to save, or the
    /// problem (stock unchanged) if the stock would become negative or too large.
    /// </summary>
    public static (StockMovement? Movement, MaterialProblem? Problem) Apply(Material material, decimal quantity, StockChange change)
    {
        var stock = material.Stock + quantity;
        if (stock < 0)
        {
            return (null, new MaterialProblem(MaterialProblemCode.NotEnoughStock, MaterialFields.Quantity, Available: material.Stock, Unit: material.Unit));
        }

        if (stock > MaterialRules.MaxQuantity)
        {
            return (null, new MaterialProblem(MaterialProblemCode.QuantityTooLarge, MaterialFields.Quantity));
        }

        material.Stock = stock;
        return (new StockMovement
        {
            MaterialId = material.Id,
            Kind = change.Kind,
            Quantity = quantity,
            StockAfter = stock,
            At = change.At,
            ById = change.ById,
            Reason = change.Reason,
            StocktakingId = change.StocktakingId,
        }, null);
    }
}
