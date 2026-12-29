using System.Text.RegularExpressions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Helpers for step texts as the specs write them.</summary>
internal static class Patterns
{
    /// <summary>The quoted values of a text, e.g. "book resources" and "View bookings".</summary>
    public static IEnumerable<string> Quoted(string text) => Regex.Matches(text, "\"([^\"]+)\"").Select(m => m.Groups[1].Value);

    /// <summary>Accessible name starting with <paramref name="text"/> as a whole word; any whitespace matches (cultures use narrow no-break spaces).</summary>
    public static Regex StartsWith(string text) =>
        new("^" + string.Join(@"\s", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape)) + @"\b");

    /// <summary>Exact text, ignoring case: specs write "the opening hours entry" for the entry "Opening hours".</summary>
    public static Regex IgnoreCase(string text) => new($"^{Regex.Escape(text)}$", RegexOptions.IgnoreCase);

    /// <summary>Unit of " per day", "per day" or "day"; anything else, e.g. no unit, is per hour.</summary>
    public static Slotter.Bookables.PriceUnit PriceUnit(string? text) =>
        text?.Trim() switch
        {
            "per day" or "day" => Slotter.Bookables.PriceUnit.Day,
            "per week" or "week" => Slotter.Bookables.PriceUnit.Week,
            _ => Slotter.Bookables.PriceUnit.Hour,
        };
}
