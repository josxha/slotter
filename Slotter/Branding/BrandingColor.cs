using System.Globalization;

namespace Slotter.Branding;

/// <summary>Parses <c>#RRGGBB</c> colours and computes their WCAG 2 contrast ratio to white.</summary>
public static class BrandingColor
{
    /// <summary>Minimum contrast to white: links and text on white, white text on buttons (WCAG AA for normal text).</summary>
    public const double MinimumContrast = 4.5;

    public static bool IsHex(string value) =>
        value.Length == 7 && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);

    /// <summary>Contrast ratio of a <c>#RRGGBB</c> colour to white, from 1 (white) to 21 (black).</summary>
    public static double ContrastToWhite(string hex)
    {
        var luminance = 0.2126 * Channel(hex, 1) + 0.7152 * Channel(hex, 3) + 0.0722 * Channel(hex, 5);
        return 1.05 / (luminance + 0.05);
    }

    private static double Channel(string hex, int start)
    {
        var c = int.Parse(hex.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
