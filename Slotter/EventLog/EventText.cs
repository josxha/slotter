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
    private static readonly HashSet<string> CodeKeys = [EventDetailKeys.Method, EventDetailKeys.Reason, EventDetailKeys.Section, EventDetailKeys.Mode, EventDetailKeys.Payment, EventDetailKeys.Kind, EventDetailKeys.Encryption, EventDetailKeys.Language];

    public static string Format(IStringLocalizer localizer, EventLogEntry entry)
    {
        var template = localizer[$"Event_{entry.Category}_{entry.Type}"];
        if (template.ResourceNotFound)
        {
            return $"{entry.Category}.{entry.Type}";
        }

        return Placeholder().Replace(template.Value, m => m.Groups[1].Value switch
        {
            "Actor" => Actor(localizer, entry),
            "Subject" => Subject(localizer, entry),
            var key when entry.Details.TryGetValue(key, out var value) => FormatValue(localizer, key, value),
            _ => m.Value,
        });
    }

    /// <summary>Actor name; "deleted user" if the account was deleted (id without name).</summary>
    public static string Actor(IStringLocalizer localizer, EventLogEntry entry) =>
        entry.ActorName ?? (entry.ActorUserId is null ? "" : DeletedUser(localizer));

    /// <summary>Affected object name; "deleted user" for a deleted account.</summary>
    public static string Subject(IStringLocalizer localizer, EventLogEntry entry) =>
        string.IsNullOrEmpty(entry.SubjectName) && entry.SubjectType == SubjectTypes.User && entry.SubjectId is not null
            ? DeletedUser(localizer)
            : entry.SubjectName ?? "";

    private static string DeletedUser(IStringLocalizer localizer) => localizer["EventLog_DeletedUser"];

    /// <summary>Label of a detail key; the key itself if no resx entry exists.</summary>
    public static string Label(IStringLocalizer localizer, string key) =>
        localizer[$"EventDetail_{key}"] is { ResourceNotFound: false } label ? label.Value : key;

    /// <summary>
    /// Display value of a detail: permissions and codes localized, an empty <see cref="EventDetailKeys.UserName"/> (removed on
    /// account deletion) as "deleted user", other values unchanged.
    /// </summary>
    public static string FormatValue(IStringLocalizer localizer, string key, string value)
    {
        if (key == EventDetailKeys.UserName && value.Length == 0)
        {
            return DeletedUser(localizer);
        }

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
