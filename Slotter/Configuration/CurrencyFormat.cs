using System.Globalization;

namespace Slotter.Configuration;

/// <summary>Formats amounts in the configured currency (<see cref="AppOptions.Currency"/>) with the current culture's number format.</summary>
public static class CurrencyFormat
{
    // ISO code -> symbol, taken from the region data of all specific cultures.
    private static readonly Dictionary<string, string> Symbols = CultureInfo.GetCultures(CultureTypes.SpecificCultures)
        .Select(c => new RegionInfo(c.Name))
        .GroupBy(r => r.ISOCurrencySymbol, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => g.First().CurrencySymbol, StringComparer.OrdinalIgnoreCase);

    public static bool IsKnown(string? isoCode) => isoCode is { Length: 3 } && Symbols.ContainsKey(isoCode);

    /// <summary>Symbol of the currency (e.g. "€" for EUR); the code itself if unknown.</summary>
    public static string Symbol(string isoCode) => Symbols.GetValueOrDefault(isoCode, isoCode);

    /// <summary>Amount with two decimals, e.g. "1,50 €" in German or "€1.50" in English for EUR.</summary>
    public static string Format(decimal amount, string isoCode)
    {
        var format = (NumberFormatInfo)CultureInfo.CurrentCulture.NumberFormat.Clone();
        format.CurrencySymbol = Symbol(isoCode);
        return amount.ToString("C2", format);
    }
}
