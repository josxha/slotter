using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Bookables;
using Slotter.Configuration;
using Slotter.Resources;
using Slotter.Tests.Authorization;

namespace Slotter.Tests;

public sealed class PriceFormatTests : IDisposable
{
    private readonly AccessControlFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Theory]
    [InlineData("en", 5.0, PriceUnit.Hour, "€5.00 / hour")]
    [InlineData("en", 20.0, PriceUnit.Day, "€20.00 / day")]
    [InlineData("de", 20.0, PriceUnit.Day, "20,00 € / Tag")]
    [InlineData("de", 0.5, PriceUnit.Hour, "0,50 € / Stunde")]
    public void Price_with_unit(string culture, double amount, PriceUnit unit, string expected) =>
        InCulture(culture, l => Assert.Equal(expected, PriceFormat.Format((decimal)amount, unit, "EUR", l)));

    [Theory]
    [InlineData("en", 1.5, 0, "€1.50 / hour")]
    [InlineData("en", 0, 20, "€20.00 / day")]
    [InlineData("en", 0.5, 20, "€0.50 / hour + €20.00 / day")]
    [InlineData("en", 0, 0, "€0.00 / hour")]
    [InlineData("de", 0.5, 20, "0,50 € / Stunde + 20,00 € / Tag")]
    public void Rates_of_a_booking(string culture, double perHour, double perDay, string expected) =>
        InCulture(culture, l => Assert.Equal(expected, PriceFormat.Rates((decimal)perHour, (decimal)perDay, "EUR", l)));

    [Theory]
    [InlineData("en", PriceUnit.Hour, "per hour")]
    [InlineData("de", PriceUnit.Day, "pro Tag")]
    public void Unit_name(string culture, PriceUnit unit, string expected) =>
        InCulture(culture, l => Assert.Equal(expected, PriceFormat.UnitName(unit, l)));

    private void InCulture(string name, Action<IStringLocalizer<AppStrings>> test)
    {
        var (culture, ui) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
        try
        {
            test(_f.Services.GetRequiredService<IStringLocalizer<AppStrings>>());
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, ui);
        }
    }
}
