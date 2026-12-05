using System.Globalization;
using Slotter.Bookables;

namespace Slotter.Tests.Bookables;

public class OptionValueLabelTests
{
    [Theory]
    [InlineData("PLA", 0.5, PriceMode.Adds, "PLA (+€0.50/h)")]
    [InlineData("Member", -0.5, PriceMode.Adds, "Member (-€0.50/h)")]
    [InlineData("Resin", 3, PriceMode.Replaces, "Resin (€3.00/h)")]
    [InlineData("None", 0, PriceMode.Adds, "None")]
    public void Label_shows_sign_only_for_surcharges(string name, double price, PriceMode mode, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en");
        try
        {
            var value = new ResourceOptionValue { Name = name, PricePerHour = (decimal)price, PriceMode = mode };
            Assert.Equal(expected, OptionValueLabel.Format(value, "EUR"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
