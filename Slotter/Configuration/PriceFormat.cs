using Microsoft.Extensions.Localization;
using Slotter.Bookables;
using Slotter.Resources;

namespace Slotter.Configuration;

/// <summary>Prices with their unit, e.g. "20.00 € / day", in the configured currency (<see cref="CurrencyFormat"/>).</summary>
public static class PriceFormat
{
    /// <summary>Amount followed by the unit, e.g. "5.00 € / hour".</summary>
    public static string Format(decimal amount, PriceUnit unit, string isoCode, IStringLocalizer<AppStrings> l) =>
        $"{CurrencyFormat.Format(amount, isoCode)} {l[$"PriceUnit_{unit}_Suffix"]}";

    /// <summary>
    /// Prices of a booking: price per hour, per day and per week joined by "+", leaving out a price of 0; the price per hour if all
    /// are 0.
    /// </summary>
    public static string Rates(decimal perHour, decimal perDay, string isoCode, IStringLocalizer<AppStrings> l) =>
        Rates(new PriceRates(perHour, perDay), isoCode, l);

    /// <inheritdoc cref="Rates(decimal, decimal, string, IStringLocalizer{AppStrings})"/>
    public static string Rates(PriceRates rates, string isoCode, IStringLocalizer<AppStrings> l)
    {
        var parts = new[] { (rates.PerHour, PriceUnit.Hour), (rates.PerDay, PriceUnit.Day), (rates.PerWeek, PriceUnit.Week) }
            .Where(p => p.Item1 != 0).Select(p => Format(p.Item1, p.Item2, isoCode, l)).ToList();
        return parts.Count == 0 ? Format(0m, PriceUnit.Hour, isoCode, l) : string.Join(" + ", parts);
    }

    /// <summary>Late fee setting, e.g. "No late fee", "5.00 € / day" or "1.5 × loan price".</summary>
    public static string LateFee(LateFeeKind kind, decimal fee, PriceUnit unit, string isoCode, IStringLocalizer<AppStrings> l) => kind switch
    {
        LateFeeKind.Amount => Format(fee, unit, isoCode, l),
        LateFeeKind.Factor => l["LateFee_FactorFormat", fee.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture)],
        _ => l["LateFeeKind_None"],
    };

    /// <summary>Name of the unit for selections, e.g. "per day".</summary>
    public static string UnitName(PriceUnit unit, IStringLocalizer<AppStrings> l) => l[$"PriceUnit_{unit}"];
}
