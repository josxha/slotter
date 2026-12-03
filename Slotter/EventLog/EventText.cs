using System.Text.RegularExpressions;
using Microsoft.Extensions.Localization;

namespace Slotter.EventLog;

/// <summary>
/// Localized display of events. Template: resx key <c>Event_{Category}_{Type}</c> with placeholders
/// <c>{Actor}</c>, <c>{Subject}</c> and detail keys. Unknown placeholders stay as-is.
/// </summary>
public static partial class EventText
{
    /// <summary>Detail keys whose value is a comma-separated list of permission names.</summary>
    private static readonly HashSet<string> PermissionKeys =
        [EventDetailKeys.Permissions, EventDetailKeys.AddedPermissions, EventDetailKeys.RemovedPermissions];

    /// <summary>Detail keys whose value is a code with resx key <c>EventValue_{Value}</c>.</summary>
    private static readonly HashSet<string> CodeKeys = [EventDetailKeys.Method, EventDetailKeys.Reason];

    public static string Format(IStringLocalizer localizer, EventLogEntry entry)
    {
        var template = localizer[$"Event_{entry.Category}_{entry.Type}"];
        if (template.ResourceNotFound)
        {
            return $"{entry.Category}.{entry.Type}";
        }

        return Placeholder().Replace(template.Value, m => m.Groups[1].Value switch
        {
            "Actor" => entry.ActorName ?? "",
            "Subject" => entry.SubjectName ?? "",
            var key when entry.Details.TryGetValue(key, out var value) => FormatValue(localizer, key, value),
            _ => m.Value,
        });
    }

    /// <summary>Label of a detail key; the key itself if no resx entry exists.</summary>
    public static string Label(IStringLocalizer localizer, string key) =>
        localizer[$"EventDetail_{key}"] is { ResourceNotFound: false } label ? label.Value : key;

    /// <summary>Display value of a detail: permissions and codes localized, other values unchanged.</summary>
    public static string FormatValue(IStringLocalizer localizer, string key, string value)
    {
        if (PermissionKeys.Contains(key))
        {
            return string.Join(", ", value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(p => Lookup(localizer, $"Permission_{p}", p)));
        }

        return CodeKeys.Contains(key) ? Lookup(localizer, $"EventValue_{value}", value) : value;
    }

    private static string Lookup(IStringLocalizer localizer, string key, string fallback) =>
        localizer[key] is { ResourceNotFound: false } s ? s.Value : fallback;

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();
}
