using Slotter.Configuration;

namespace Slotter.Bookables;

public static class OptionValueLabel
{
    /// <summary>
    /// Option value with its price per hour for selection lists: "PLA (+€0.50/h)" for surcharges,
    /// "Member (-€0.50/h)" for discounts, "Resin (€3.00/h)" for replacing prices, the name alone for 0.
    /// </summary>
    public static string Format(ResourceOptionValue value, string isoCode) =>
        value.PricePerHour == 0
            ? value.Name
            : $"{value.Name} ({(value.PriceMode == PriceMode.Adds && value.PricePerHour > 0 ? "+" : "")}{CurrencyFormat.Format(value.PricePerHour, isoCode)}/h)";
}
