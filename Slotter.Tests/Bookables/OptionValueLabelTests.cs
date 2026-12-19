using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Bookables;
using Slotter.Resources;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Bookables;

public sealed class OptionValueLabelTests : IDisposable
{
    private readonly AccessControlFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Theory]
    [InlineData("PLA", 0.5, PriceMode.Adds, PriceUnit.Hour, "PLA (+€0.50 / hour)")]
    [InlineData("Member", -0.5, PriceMode.Adds, PriceUnit.Hour, "Member (-€0.50 / hour)")]
    [InlineData("Resin", 3, PriceMode.Replaces, PriceUnit.Hour, "Resin (€3.00 / hour)")]
    [InlineData("Lending", 5, PriceMode.Replaces, PriceUnit.Day, "Lending (€5.00 / day)")]
    [InlineData("None", 0, PriceMode.Adds, PriceUnit.Day, "None")]
    public void Label_shows_sign_only_for_surcharges_and_the_unit(string name, double price, PriceMode mode, PriceUnit unit, string expected)
    {
        var (culture, ui) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        try
        {
            var value = new ResourceOptionValue { Name = name, Price = (decimal)price, PriceUnit = unit, PriceMode = mode };
            Assert.Equal(expected, OptionValueLabel.Format(value, "EUR", _f.Services.GetRequiredService<IStringLocalizer<AppStrings>>()));
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, ui);
        }
    }
}
