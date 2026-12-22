using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.Configuration;
using Slotter.Materials;

namespace Slotter.Components;

/// <summary>Localized texts of materials: quantities with unit, prices and problems.</summary>
public static class MaterialText
{
    /// <summary>Number format of quantity fields; without it the 3 stored decimals would show, e.g. "20.000".</summary>
    public const string QuantityFormat = "0.###";

    /// <summary>E.g. "1 sheet", "20 sheets", "1.5 m".</summary>
    public static string Quantity(decimal quantity, MaterialUnit unit, IStringLocalizer l) =>
        $"{quantity.ToString(QuantityFormat, CultureInfo.CurrentCulture)} {l[$"MaterialUnit_{unit}_{(quantity == 1 ? "One" : "Many")}"]}";

    /// <summary>Quantity with sign, e.g. "+10", "-2".</summary>
    public static string Change(decimal quantity) => quantity.ToString("+0.###;-0.###;0", CultureInfo.CurrentCulture);

    public static string UnitName(MaterialUnit unit, IStringLocalizer l) => l[$"MaterialUnit_{unit}_One"];

    /// <summary>E.g. "€8.50 per sheet".</summary>
    public static string Price(Material material, string currency, IStringLocalizer l) =>
        l["Mat_PricePerUnit", CurrencyFormat.Format(material.Price, currency), UnitName(material.Unit, l)];

    /// <summary>E.g. "2 sheets Acrylic glass 3 mm".</summary>
    public static string Line(MaterialSaleLine line, IStringLocalizer l) => $"{Quantity(line.Quantity, line.Unit, l)} {line.MaterialName}";

    public static string Problem(MaterialProblem problem, IStringLocalizer l) => problem.Code switch
    {
        MaterialProblemCode.NotEnoughStock => l["Material_Problem_NotEnoughStock", Quantity(problem.Available!.Value, problem.Unit!.Value, l)],
        MaterialProblemCode.CountAgain => l["Material_Problem_CountAgain", problem.MaterialName!],
        _ => l[$"Material_Problem_{problem.Code}"],
    };

    /// <summary>The problems of a field, and of a row if given, as one text; null if there are none.</summary>
    public static string? Problems(IEnumerable<MaterialProblem> problems, string field, IStringLocalizer l, int? row = null)
    {
        var texts = problems.Where(p => p.Field == field && p.Row == row).Select(p => Problem(p, l)).ToList();
        return texts.Count == 0 ? null : string.Join(" ", texts);
    }
}
