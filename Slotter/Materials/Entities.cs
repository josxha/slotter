namespace Slotter.Materials;

/// <summary>Unit of a material's quantities and price. Stored as text; UI name from resx <c>MaterialUnit_{name}_One</c> and <c>_Many</c>.</summary>
public enum MaterialUnit
{
    Piece,
    Sheet,
    Metre,
    SquareMetre,
    Kilogram,
    Gram,
    Litre,
    Millilitre,
}

/// <summary>A material for sale. <see cref="Stock"/> changes only through <see cref="StockLedger"/>.</summary>
public sealed class Material
{
    public const int NameMaxLength = 100;
    public const int TypeMaxLength = 50;
    public const int DescriptionMaxLength = 1000;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Upper-case <see cref="Name"/>, unique.</summary>
    public string NormalizedName { get; set; } = "";

    /// <summary>Free text to group materials, e.g. "Acrylic glass".</summary>
    public string Type { get; set; } = "";

    /// <summary>Fixed after creation: the stock history has no unit of its own.</summary>
    public MaterialUnit Unit { get; set; }

    /// <summary>Price per unit.</summary>
    public decimal Price { get; set; }

    public string? Description { get; set; }

    /// <summary>False: not for sale and hidden from users without a material permission.</summary>
    public bool Offered { get; set; } = true;

    public decimal Stock { get; set; }
}

/// <summary>Why a stock changed. Stored as text; UI name from resx <c>StockMovement_{name}</c>.</summary>
public enum StockMovementKind
{
    Opening,
    Delivery,
    Sale,
    InternalUse,
    Cancellation,
    WriteOff,
    Stocktaking,
}

/// <summary>One stock change of a material.</summary>
public sealed class StockMovement
{
    public const int ReasonMaxLength = 200;

    public long Id { get; set; }

    public int MaterialId { get; set; }

    public StockMovementKind Kind { get; set; }

    /// <summary>Signed change.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Stock after the change.</summary>
    public decimal StockAfter { get; set; }

    /// <summary>UTC.</summary>
    public DateTime At { get; set; }

    /// <summary>The acting user. Null after that account was deleted or the sale anonymized.</summary>
    public string? ById { get; set; }

    /// <summary>Reason of a write-off or note of a delivery.</summary>
    public string? Reason { get; set; }

    public int? SaleId { get; set; }

    public int? StocktakingId { get; set; }
}

public enum MaterialSaleKind
{
    Sale,

    /// <summary>Taken without payment; the lines keep the price to report the material value.</summary>
    InternalUse,
}

/// <summary>A sale or internal use of materials. It counts as paid when it is recorded.</summary>
public sealed class MaterialSale
{
    public const int PurposeMaxLength = 200;

    public int Id { get; set; }

    public MaterialSaleKind Kind { get; set; }

    /// <summary>UTC.</summary>
    public DateTime SoldAt { get; set; }

    /// <summary>The seller, or who took the material. Null after that account was deleted or the sale anonymized.</summary>
    public string? SoldById { get; set; }

    /// <summary>Only for <see cref="MaterialSaleKind.Sale"/>. Null: none given, or removed.</summary>
    public string? BuyerId { get; set; }

    /// <summary>Only for <see cref="MaterialSaleKind.InternalUse"/>.</summary>
    public string? Purpose { get; set; }

    /// <summary>UTC; null while not cancelled.</summary>
    public DateTime? CancelledAt { get; set; }

    public string? CancelledById { get; set; }

    public List<MaterialSaleLine> Lines { get; set; } = [];

    /// <summary>Sum of the lines at the prices of the sale.</summary>
    public decimal Value => Lines.Sum(l => l.Amount);

    /// <summary>Amount paid: 0 for internal use.</summary>
    public decimal Total => Kind == MaterialSaleKind.Sale ? Value : 0m;
}

/// <summary>A material of a sale with name, unit and price at that time.</summary>
public sealed class MaterialSaleLine
{
    public int Id { get; set; }

    public int SaleId { get; set; }

    public int MaterialId { get; set; }

    public string MaterialName { get; set; } = "";

    public MaterialUnit Unit { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal Amount => MaterialRules.Amount(Quantity, UnitPrice);
}

/// <summary>A stocktaking; open while <see cref="CompletedAt"/> is null. At most one is open.</summary>
public sealed class Stocktaking
{
    public int Id { get; set; }

    /// <summary>UTC.</summary>
    public DateTime StartedAt { get; set; }

    public string? StartedById { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? CompletedAt { get; set; }

    public string? CompletedById { get; set; }

    public List<StocktakingLine> Lines { get; set; } = [];
}

/// <summary>Count of one material.</summary>
public sealed class StocktakingLine
{
    public int StocktakingId { get; set; }

    public int MaterialId { get; set; }

    public Material? Material { get; set; }

    /// <summary>Null while not counted.</summary>
    public decimal? Counted { get; set; }

    /// <summary>Stock when <see cref="Counted"/> was entered, so later sales do not change the difference.</summary>
    public decimal? StockAtCount { get; set; }

    public decimal? Difference => Counted - StockAtCount;
}
