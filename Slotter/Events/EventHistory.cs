using Slotter.Time;
using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.Bookings;
using Slotter.Configuration;
using Slotter.History;

namespace Slotter.Events;

/// <summary>
/// Field values of an event as culture-independent lines for the history (see <see cref="FieldHistory"/>). Interval: two lines;
/// places, fee and budget: one line or none if not set; responsible: the user id (so account deletion leaves no name); resources: <see cref="ResourceLine"/> per resource,
/// sorted by name; description and reason: one entry per line.
/// </summary>
public static class EventHistory
{
    public const string Name = EventFields.Name;
    public const string Interval = "Interval";
    public const string Places = EventFields.Places;
    public const string Fee = EventFields.Fee;
    public const string Responsible = EventFields.Responsible;
    public const string Budget = EventFields.Budget;
    public const string Resources = EventFields.Resources;
    public const string Description = EventFields.Description;
    public const string Reason = EventFields.Reason;
    public const string Registration = EventFields.Registration;
    public const string CompletionRole = EventFields.CompletionRole;
    public const string Questions = EventFields.Questions;

    /// <summary>Fields compared on change, in display order. <see cref="Reason"/> only appears in cancelled entries.</summary>
    public static readonly IReadOnlyList<string> Fields =
        [Name, Interval, Places, Fee, Budget, Responsible, Resources, Description, Registration, CompletionRole, Questions];

    /// <param name="ev">With resources and their resource, registration roles, completion roles and questions loaded.</param>
    /// <param name="responsibleId">User id of the responsible user; null if none.</param>
    /// <param name="roleNames">Role id → name; unknown ids are shown as id.</param>
    /// <param name="budgetName">Name of the event's budget; null if none.</param>
    public static Dictionary<string, List<string>> Snapshot(Event ev, string? responsibleId, IReadOnlyDictionary<string, string>? roleNames = null,
        string? budgetName = null) => new()
    {
        [Name] = [ev.Name],
        [Interval] = FieldHistory.Interval(ev.Start, ev.End),
        [Places] = ev.Places is { } places ? [places.ToString(CultureInfo.InvariantCulture)] : [],
        [Fee] = ev.Fee is { } fee ? [fee.ToString("0.00", CultureInfo.InvariantCulture)] : [],
        [Budget] = budgetName is { } budget ? [budget] : [],
        [Responsible] = responsibleId is { Length: > 0 } ? [responsibleId] : [],
        [Resources] = ResourceLines(ev.Resources),
        [Description] = FieldHistory.Lines(ev.Description),
        [Registration] = RegistrationLines(ev, roleNames),
        [CompletionRole] = ev.CompletionRoles.Select(r => RoleName(r.RoleId, roleNames)).Order(StringComparer.OrdinalIgnoreCase).ToList(),
        [Questions] = ev.Questions.OrderBy(q => q.Position).Select(QuestionLine).ToList(),
    };

    /// <summary><c>off</c>; or <c>on</c> followed by <c>all</c> or one <c>role:Name</c> line per access role, sorted.</summary>
    public static List<string> RegistrationLines(Event ev, IReadOnlyDictionary<string, string>? roleNames)
    {
        if (!ev.RegistrationEnabled)
        {
            return [RegistrationOff];
        }

        List<string> lines = [RegistrationOn];
        if (ev.RegistrationAccess == EventRegistrationAccess.AllUsers)
        {
            lines.Add(AccessAll);
        }
        else
        {
            lines.AddRange(ev.RegistrationRoles.Select(r => RolePrefix + RoleName(r.RoleId, roleNames)).Order(StringComparer.OrdinalIgnoreCase));
        }

        if (ev.MinimumParticipants is { } minimum && ev.MinimumLead is { } lead)
        {
            lines.Add(MinimumLine(minimum, lead));
        }

        return lines;
    }

    /// <summary><c>I passed the quiz (checkbox, required)</c>, <c>Paid via (select: Cash, Invoice)</c>, <c>Notes (text, 200)</c>.</summary>
    public static string QuestionLine(EventQuestion q)
    {
        var type = q.Type.ToString().ToLowerInvariant();
        var detail = q.Type switch
        {
            Bookings.BookingAttributeType.Select => $"{type}: {string.Join(", ", q.Choices)}",
            Bookings.BookingAttributeType.Text => $"{type}, {q.MaxLength.ToString(CultureInfo.InvariantCulture)}",
            _ => type,
        };
        return $"{q.Label} ({detail}{(q.Required ? ", required" : "")}){(q.Url is { } url ? " " + url : "")}";
    }

    public const string RegistrationOn = "on";
    public const string RegistrationOff = "off";
    public const string AccessAll = "all";
    public const string RolePrefix = "role:";
    public const string MinimumPrefix = "minimum:";

    /// <summary><c>minimum:4:2:Days</c>: 4 participants, deadline 2 days before the start.</summary>
    public static string MinimumLine(int minimum, EventLead lead) =>
        $"{MinimumPrefix}{minimum.ToString(CultureInfo.InvariantCulture)}:{lead.Amount.ToString(CultureInfo.InvariantCulture)}:{lead.Unit}";

    /// <summary>Minimum and deadline of a <see cref="MinimumLine"/>; null if the line has another format.</summary>
    public static (int Minimum, EventLead Lead)? ParseMinimumLine(string line)
    {
        var parts = line.Split(':');
        return parts.Length == 4 && parts[0] + ":" == MinimumPrefix
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minimum)
            && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
            && Enum.TryParse<TimeUnit>(parts[3], out var unit)
            ? (minimum, new EventLead(amount, unit))
            : null;
    }

    private static string RoleName(string id, IReadOnlyDictionary<string, string>? names) => names?.GetValueOrDefault(id) ?? id;

    /// <summary>The fields whose lines differ, in <see cref="Fields"/> order.</summary>
    public static List<EventFieldChange> Compare(Dictionary<string, List<string>> before, Dictionary<string, List<string>> after) =>
        FieldHistory.Compare(Fields, before, after, (f, b, a) => new EventFieldChange(f, b, a));

    /// <summary>The change of a resource deletion: <paramref name="resourceId"/> leaves the resources of <paramref name="ev"/>.</summary>
    public static List<EventFieldChange> ResourceRemoved(Event ev, int resourceId) =>
        [new(Resources, ResourceLines(ev.Resources), ResourceLines(ev.Resources.Where(r => r.ResourceId != resourceId)))];

    /// <summary>The reason of a cancelled entry.</summary>
    public static List<EventFieldChange> Cancellation(string reason) => [new(Reason, [], FieldHistory.Lines(reason))];

    /// <summary>Sorted by name, case-insensitive and culture-independent, then by mode.</summary>
    public static List<string> ResourceLines(IEnumerable<EventResource> resources) =>
        resources.OrderBy(r => r.Resource!.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Mode).Select(ResourceLine).ToList();

    /// <summary><c>use:all:Laser cutter</c>, <c>block:2:Prusa MK4</c>.</summary>
    public static string ResourceLine(EventResource r) =>
        $"{(r.Mode == EventResourceMode.Use ? "use" : "block")}:{r.Instances?.ToString(CultureInfo.InvariantCulture) ?? "all"}:{r.Resource!.Name}";

    /// <summary>Mode, instances (null = all) and name of a <see cref="ResourceLine"/>; null if the line has another format.</summary>
    public static (EventResourceMode Mode, int? Instances, string Name)? ParseResourceLine(string line)
    {
        var parts = line.Split(':', 3);
        if (parts.Length != 3 || parts[0] is not ("use" or "block"))
        {
            return null;
        }

        var mode = parts[0] == "use" ? EventResourceMode.Use : EventResourceMode.Block;
        if (parts[1] == "all")
        {
            return (mode, null, parts[2]);
        }

        return int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? (mode, n, parts[2]) : null;
    }

    /// <summary>
    /// "Field: old → new" per changed field for the event log; lines joined with ", ", "–" if none. Description (too long) and
    /// responsible (a name would stay after account deletion) are named only; the history shows them.
    /// </summary>
    public static List<string> LogChanges(IEnumerable<EventFieldChange> fields) =>
        fields.Select(f => f.Field is Description or Responsible ? f.Field : $"{f.Field}: {LogValue(f.Field, f.Before)} → {LogValue(f.Field, f.After)}").ToList();

    /// <summary>Lines of <paramref name="field"/> for display in the current culture.</summary>
    public static IReadOnlyList<string> Display(string field, IReadOnlyList<string> lines, IStringLocalizer localizer, string currency) => field switch
    {
        Interval when FieldHistory.ParseInterval(lines) is var (start, end) => [BookingFormat.Interval(start, end)],
        Fee => lines.Select(l => decimal.TryParse(l, NumberStyles.Number, CultureInfo.InvariantCulture, out var fee)
            ? CurrencyFormat.Format(fee, currency) : l).ToList(),
        Resources => lines.Select(l => ParseResourceLine(l) is var (mode, instances, name)
            ? instances is { } n
                ? localizer["Event_History_ResourceInstances", localizer[$"Event_Mode_{mode}"], name, n].Value
                : localizer["Event_History_Resource", localizer[$"Event_Mode_{mode}"], name].Value
            : l).ToList(),
        Registration => lines.Select(l => l switch
        {
            RegistrationOn => localizer["Event_History_RegistrationOn"].Value,
            RegistrationOff => localizer["Event_History_RegistrationOff"].Value,
            AccessAll => localizer["Event_History_AccessAll"].Value,
            _ when l.StartsWith(RolePrefix, StringComparison.Ordinal) => localizer["Event_History_AccessRole", l[RolePrefix.Length..]].Value,
            _ when ParseMinimumLine(l) is var (minimum, lead) => localizer["Event_History_Minimum", minimum, EventFormat.Lead(lead, localizer)].Value,
            _ => l,
        }).ToList(),
        Responsible => lines.Select(l => l.Length == 0 ? localizer["Booking_DeletedUser"].Value : l).ToList(),
        _ => lines,
    };

    private static string LogValue(string field, IReadOnlyList<string> lines) => lines.Count == 0 ? "–" : field switch
    {
        Interval when FieldHistory.ParseInterval(lines) is var (start, end) => BookingFormat.InvariantInterval(start, end),
        Resources => string.Join(", ", lines.Select(l => ParseResourceLine(l) is var (mode, n, name)
            ? $"{name} ({(mode == EventResourceMode.Use ? "uses" : "blocks")} {n?.ToString(CultureInfo.InvariantCulture) ?? "all"})"
            : l)),
        _ => string.Join(", ", lines),
    };
}
