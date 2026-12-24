using System.Globalization;
using System.Text;
using Microsoft.Extensions.Localization;
using Slotter.Payments;
using Slotter.Resources;

namespace Slotter.Statistics;

/// <summary>
/// CSV form of a <see cref="StatisticsExport"/>: header in the UI language, the culture's list separator (";" in German, "," in
/// English) and number format, times as <c>yyyy-MM-dd HH:mm</c>, fields quoted where needed (RFC 4180).
/// </summary>
public static class StatisticsCsv
{
    public static string FileName(DateOnly from, DateOnly to) =>
        $"statistics-{from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}-{to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.csv";

    public static string Write(StatisticsExport export, CultureInfo culture, IStringLocalizer<AppStrings> l)
    {
        var separator = culture.TextInfo.ListSeparator is { Length: 1 } s ? s : ",";
        var csv = new StringBuilder();
        void Line(IEnumerable<string> fields) => csv.Append(string.Join(separator, fields.Select(f => Quote(f, separator)))).Append("\r\n");

        Line([
            l["Statistics_Resource"], l["Statistics_Group"], l["Statistics_Start"], l["Statistics_End"], l["Statistics_Hours"],
            l["Statistics_Price"], l["Statistics_PaymentStatus"], .. export.Dimensions.Select(d => Text(d.Label)),
        ]);
        foreach (var row in export.Rows)
        {
            var b = row.Booking;
            Line([
                Text(row.ResourceName),
                Text(row.GroupName ?? ""),
                b.Start.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                b.End.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                b.Hours.ToString("0.##", culture),
                b.Total.ToString("0.00", culture),
                row.PaymentStatus == PaymentStatus.Paid ? l["Statistics_Paid"] : l["Statistics_NotPaid"],
                .. export.Dimensions.Select(d => b.Values.TryGetValue(d.Key, out var v) ? Text(ValueText(d, v.Value, v.Label, l)) : ""),
            ]);
        }

        return csv.ToString();
    }

    /// <summary>Display text of a dimension value; checkbox values as yes and no, missing values empty.</summary>
    public static string ValueText(StatisticsDimension dimension, string? value, string? label, IStringLocalizer<AppStrings> l) =>
        value is null ? ""
        : dimension.IsCheckbox ? (value == Bookings.BookingAttributeRules.True ? l["Statistics_Yes"] : l["Statistics_No"])
        : label ?? value;

    /// <summary>
    /// Prefixes text that a spreadsheet would run as a formula (starting with =, +, -, @, tab or carriage return) with an apostrophe.
    /// Users can enter such text, e.g. as their own attribute value.
    /// </summary>
    public static string Text(string value) => value.Length > 0 && "=+-@\t\r".Contains(value[0]) ? "'" + value : value;

    private static string Quote(string field, string separator) =>
        field.Contains(separator) || field.Contains('"') || field.Contains('\n') || field.Contains('\r')
            ? $"\"{field.Replace("\"", "\"\"")}\""
            : field;
}
