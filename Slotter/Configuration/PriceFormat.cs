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
    /// Prices of a booking: price per hour and price per day joined by "+", leaving out a price of 0; the price per hour if both
    /// are 0.
    /// </summary>
    public static string Rates(decimal perHour, decimal perDay, string isoCode, IStringLocalizer<AppStrings> l)
    {
        if (perDay == 0)
        {
            return Format(perHour, PriceUnit.Hour, isoCode, l);
        }

        var day = Format(perDay, PriceUnit.Day, isoCode, l);
        return perHour == 0 ? day : $"{Format(perHour, PriceUnit.Hour, isoCode, l)} + {day}";
    }

    /// <summary>Name of the unit for selections, e.g. "per day".</summary>
    public static string UnitName(PriceUnit unit, IStringLocalizer<AppStrings> l) => l[$"PriceUnit_{unit}"];
}
