using Slotter.Materials;

namespace Slotter.Tests.Materials;

public sealed class MaterialRulesTests
{
    [Theory]
    [InlineData("0", MaterialUnit.Metre, false, MaterialProblemCode.QuantityRequired)]
    [InlineData("0", MaterialUnit.Metre, true, null)]
    [InlineData("-1", MaterialUnit.Metre, true, MaterialProblemCode.QuantityRequired)]
    [InlineData("0.5", MaterialUnit.Piece, false, MaterialProblemCode.QuantityNotWhole)]
    [InlineData("0.5", MaterialUnit.Sheet, false, MaterialProblemCode.QuantityNotWhole)]
    [InlineData("2.000", MaterialUnit.Sheet, false, null)]
    [InlineData("0.125", MaterialUnit.Kilogram, false, null)]
    [InlineData("0.1255", MaterialUnit.Kilogram, false, MaterialProblemCode.QuantityTooPrecise)]
    [InlineData("1000000", MaterialUnit.Gram, false, MaterialProblemCode.QuantityTooLarge)]
    public void Quantity(string quantity, MaterialUnit unit, bool allowZero, MaterialProblemCode? expected) =>
        Assert.Equal(expected, MaterialRules.CheckQuantity(decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture), unit, allowZero)?.Code);

    [Fact]
    public void Texts_are_trimmed_and_checked()
    {
        var valid = new Material { Name = " Finnboard ", Type = " Board ", Description = " ", Price = 2m };
        Assert.Empty(MaterialRules.NormalizeAndValidate(valid));
        Assert.Equal(("Finnboard", "FINNBOARD", "Board", null), (valid.Name, valid.NormalizedName, valid.Type, valid.Description));

        Assert.Equal([MaterialProblemCode.NameRequired, MaterialProblemCode.TypeRequired, MaterialProblemCode.PriceInvalid],
            MaterialRules.NormalizeAndValidate(new Material { Price = -1 }).Select(p => p.Code));
        var tooLong = new Material { Name = new('n', 101), Type = new('t', 51), Description = new('d', 1001), Price = 0.005m };
        Assert.Equal([MaterialProblemCode.NameTooLong, MaterialProblemCode.TypeTooLong, MaterialProblemCode.DescriptionTooLong, MaterialProblemCode.PriceInvalid],
            MaterialRules.NormalizeAndValidate(tooLong).Select(p => p.Code));
    }

    [Fact]
    public void Amounts_are_rounded_half_up_per_line() => Assert.Equal(0.13m, MaterialRules.Amount(0.25m, 0.50m));

    [Fact]
    public void Ledger_changes_stock_and_movement_together_or_not_at_all()
    {
        var material = new Material { Id = 7, Stock = 3 };
        var change = new StockChange(StockMovementKind.WriteOff, DateTime.UnixEpoch, "u", "Broken");

        var (movement, _) = StockLedger.Apply(material, -2, change);
        Assert.Equal((7, -2m, 1m, "Broken"), (movement!.MaterialId, movement.Quantity, movement.StockAfter, movement.Reason));

        var (none, problem) = StockLedger.Apply(material, -2, change);
        Assert.Null(none);
        Assert.Equal((MaterialProblemCode.NotEnoughStock, 1m), (problem!.Code, problem.Available));
        Assert.Equal(MaterialProblemCode.QuantityTooLarge, StockLedger.Apply(material, MaterialRules.MaxQuantity, change).Problem!.Code);
        Assert.Equal(1m, material.Stock);
    }
}
