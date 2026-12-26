using System.Globalization;

namespace Slotter.Statistics;

/// <summary>
/// Query parameters of the statistics page and export: <c>from</c>, <c>to</c> (<c>yyyy-MM-dd</c>), <c>group</c>, <c>resource</c>,
/// <c>breakdown</c> (dimension key) and repeatable <c>f=&lt;dimension key&gt;=&lt;value&gt;</c>; an empty value filters for "No value".
/// Invalid values are ignored.
/// </summary>
public static class StatisticsUrl
{
    public const string FilterParameter = "f";

    public static StatisticsQuery Parse(IEnumerable<(string Key, string Value)> parameters, out string? breakdown)
    {
        DateOnly? from = null, to = null;
        int? group = null, resource = null;
        breakdown = null;
        var filters = new Dictionary<string, List<string?>>();
        foreach (var (key, value) in parameters)
        {
            switch (key)
            {
                case "from": from = Date(value); break;
                case "to": to = Date(value); break;
                case "group": group = Id(value); break;
                case "resource": resource = Id(value); break;
                case "breakdown": breakdown = value; break;
                case FilterParameter when value.IndexOf('=') is var i and > 0:
                    var dimension = value[..i];
                    var filterValue = value[(i + 1)..];
                    if (!filters.TryGetValue(dimension, out var list))
                    {
                        filters[dimension] = list = [];
                    }

                    list.Add(filterValue.Length == 0 ? null : filterValue);
                    break;
            }
        }

        return new StatisticsQuery(from, to, resource is not null ? new StatisticsScope(ResourceId: resource) : new StatisticsScope(group),
            filters.Count == 0 ? null : filters.ToDictionary(f => f.Key, f => (IReadOnlyList<string?>)f.Value));
    }

    public static StatisticsQuery Parse(IEnumerable<(string Key, string Value)> parameters) => Parse(parameters, out _);

    /// <summary>Query string (with leading "?" or empty) for <paramref name="query"/>; dates only if given.</summary>
    public static string Format(StatisticsQuery query, string? breakdown)
    {
        var parts = new List<string>();
        void Add(string key, string? value)
        {
            if (value is not null)
            {
                parts.Add($"{key}={Uri.EscapeDataString(value)}");
            }
        }

        Add("from", query.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add("to", query.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add("group", query.Scope?.ResourceId is null ? query.Scope?.GroupId?.ToString(CultureInfo.InvariantCulture) : null);
        Add("resource", query.Scope?.ResourceId?.ToString(CultureInfo.InvariantCulture));
        Add("breakdown", breakdown);
        foreach (var (dimension, values) in query.Filters ?? new Dictionary<string, IReadOnlyList<string?>>())
        {
            foreach (var value in values)
            {
                Add(FilterParameter, $"{dimension}={value}");
            }
        }

        return parts.Count == 0 ? "" : "?" + string.Join("&", parts);
    }

    private static DateOnly? Date(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    private static int? Id(string value) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
}
