using System.Globalization;
using MudBlazor;
using MudBlazor.Utilities.Exceptions;

namespace Slotter.Components.Shared;

/// <summary>
/// Converter for decimal inputs (prices, durations). Shows the number with the decimal separator of the current culture and
/// accepts both "." and "," as decimal separator, so "1.5" and "1,5" both mean 1.5 in German. MudBlazor's default converter
/// reads the other separator as group separator ("1.50" becomes 150 in German), so this converter allows no group separators
/// and rejects input with more than one separator. A separator that is the culture's group separator followed by exactly three
/// digits ("1.000" in German, "1,000" in English) is rejected too, as it may mean a thousand.
/// </summary>
public sealed class DecimalConverter(string format, int? maxDecimals = null)
    : IReversibleConverter<decimal, string?>, IReversibleConverter<decimal?, string?>
{
    /// <summary>Two decimals, e.g. "12,50" in German; input with more decimals is rejected.</summary>
    public static DecimalConverter Money { get; } = new("0.00", 2);

    /// <summary>All decimals without trailing zeros, e.g. "1,5" in German.</summary>
    public static DecimalConverter Number { get; } = new("0.############################");

    public string Convert(decimal input) => input.ToString(format, CultureInfo.CurrentCulture);

    public string? Convert(decimal? input) => input is { } value ? Convert(value) : null;

    public decimal ConvertBack(string? input) => Parse(input) ?? 0;

    decimal? IReversibleConverter<decimal?, string?>.ConvertBack(string? input) => Parse(input);

    /// <summary>
    /// Reads <paramref name="input"/> with "." or "," as decimal separator. Null for empty input; throws
    /// <see cref="ConversionException"/> for anything else that is not a number or may be meant with a group separator.
    /// </summary>
    public decimal? Parse(string? input)
    {
        var text = input?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var separator = text.IndexOfAny(['.', ',']);
        var decimals = separator < 0 ? 0 : text.Length - separator - 1;
        var mayBeGroup = separator >= 0 && decimals == 3 && text[separator].ToString() == CultureInfo.CurrentCulture.NumberFormat.NumberGroupSeparator;
        if (text.LastIndexOfAny(['.', ',']) == separator && !mayBeGroup && decimals <= (maxDecimals ?? int.MaxValue) &&
            decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture,
                out var value))
        {
            return value;
        }

        throw new ConversionException("Converter_InvalidNumber");
    }
}
