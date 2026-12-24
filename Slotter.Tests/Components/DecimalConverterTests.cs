using System.Globalization;
using MudBlazor;
using MudBlazor.Utilities.Exceptions;
using Slotter.Components.Shared;

namespace Slotter.Tests.Components;

public sealed class DecimalConverterTests : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;

    public void Dispose() => CultureInfo.CurrentCulture = _culture;

    [Theory]
    [InlineData("de", "1,5", 1.5)]
    [InlineData("de", "1.5", 1.5)]
    [InlineData("de", "1.50", 1.5)]
    [InlineData("de", "12", 12)]
    [InlineData("de", " -0,25 ", -0.25)]
    [InlineData("en", "1.5", 1.5)]
    [InlineData("en", "1,5", 1.5)]
    public void Point_and_comma_are_decimal_separators(string culture, string input, double expected)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        Assert.Equal((decimal)expected, DecimalConverter.Money.ConvertBack(input));
    }

    [Theory]
    [InlineData("de", "1.000")]
    [InlineData("en", "1,000")]
    [InlineData("en", "1,500")]
    [InlineData("de", "12.345")]
    [InlineData("en", "12.345")]
    public void Money_rejects_more_than_two_decimals(string culture, string input)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        Assert.Throws<ConversionException>(() => DecimalConverter.Money.ConvertBack(input));
    }

    [Theory]
    [InlineData("de", "1.000")]
    [InlineData("en", "1,500")]
    public void Number_rejects_a_group_separator_with_three_digits(string culture, string input)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        Assert.Throws<ConversionException>(() => DecimalConverter.Number.ConvertBack(input));
    }

    [Theory]
    [InlineData("de", "1,125", "1.125")]
    [InlineData("en", "1.125", "1.125")]
    [InlineData("de", "0,8333", "0.8333")]
    public void Number_takes_more_decimals_after_the_decimal_separator(string culture, string input, string expected)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), DecimalConverter.Number.ConvertBack(input));
    }

    [Theory]
    [InlineData("1.234,50")]
    [InlineData("1,234.50")]
    [InlineData("1.234.567")]
    [InlineData("12 €")]
    [InlineData("abc")]
    public void Group_separators_and_other_text_are_rejected(string input) =>
        Assert.Throws<ConversionException>(() => DecimalConverter.Money.ConvertBack(input));

    [Fact]
    public void Empty_input_is_null_or_zero()
    {
        Assert.Null(((IReversibleConverter<decimal?, string?>)DecimalConverter.Money).ConvertBack(" "));
        Assert.Equal(0m, DecimalConverter.Money.ConvertBack(""));
    }

    [Theory]
    [InlineData("de", "1234,50", "1,5")]
    [InlineData("en", "1234.50", "1.5")]
    public void Shows_the_separator_of_the_culture_without_group_separators(string culture, string money, string number)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        Assert.Equal(money, DecimalConverter.Money.Convert(1234.5m));
        Assert.Equal(number, DecimalConverter.Number.Convert(1.50m));
        Assert.Null(DecimalConverter.Money.Convert((decimal?)null));
    }
}
