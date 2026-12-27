using Microsoft.Extensions.Localization;
using Slotter.Configuration;
using Slotter.Localization;
using Slotter.Resources;

namespace Slotter.Bookables;

public static class OptionValueLabel
{
    /// <summary>
    /// Option value with its price and unit for selection lists: "PLA (+0.50 € / hour)" for surcharges,
    /// "Member (-0.50 € / hour)" for discounts, "Resin (3.00 € / hour)" for replacing prices, the name alone for 0.
    /// </summary>
    public static string Format(ResourceOptionValue value, string isoCode, IStringLocalizer<AppStrings> l) =>
        value.Price == 0
            ? value.LocalName()
            : $"{value.LocalName()} ({(value.PriceMode == PriceMode.Adds && value.Price > 0 ? "+" : "")}{PriceFormat.Format(value.Price, value.PriceUnit, isoCode, l)})";
}
