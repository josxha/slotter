using Microsoft.Extensions.Localization;

namespace Slotter.Events;

/// <summary>Display texts for events.</summary>
public static class EventFormat
{
    /// <summary>"Uses: Laser cutter, 3D printer (2 of 4) · Blocks: …"; empty if there are no resources.</summary>
    public static string Resources(IEnumerable<EventResourceSummary> resources, IStringLocalizer localizer)
    {
        var list = resources.ToList();
        var parts = new List<string>();
        foreach (var mode in new[] { EventResourceMode.Use, EventResourceMode.Block })
        {
            var names = list.Where(r => r.Mode == mode).Select(r => Resource(r, localizer)).ToList();
            if (names.Count > 0)
            {
                parts.Add($"{localizer[$"Event_Mode_{mode}"]}: {string.Join(", ", names)}");
            }
        }

        return string.Join(" · ", parts);
    }

    /// <summary>The resource name, with "(n of m)" if not all instances.</summary>
    public static string Resource(EventResourceSummary r, IStringLocalizer localizer) =>
        r.Instances is { } n && n < r.ResourceInstances ? $"{r.Name} ({localizer["Event_InstancesOf", n, r.ResourceInstances]})" : r.Name;

    /// <summary>"3 / 5", "3" without places, "–" with registration off.</summary>
    public static string Registered(bool enabled, int registered, int? places, IStringLocalizer localizer) =>
        !enabled ? "–" : places is { } p ? localizer["Event_RegisteredOf", registered, p] : registered.ToString(System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>"2 free places", "1 free place", "No places left", "Unlimited" for events without places.</summary>
    public static string FreePlaces(int? free, IStringLocalizer localizer) =>
        free switch
        {
            null => localizer["Event_PlacesUnlimited"],
            0 => localizer["Event_NoPlacesLeft"],
            1 => localizer["Event_FreePlace", 1],
            var n => localizer["Event_FreePlaces", n],
        };

    /// <summary>"2 days", "1 hour", "30 minutes".</summary>
    public static string Lead(EventLead lead, IStringLocalizer localizer) =>
        localizer[$"Duration_{lead.Unit}_{(lead.Amount == 1 ? "One" : "Other")}", lead.Amount];

    /// <summary>The cancellation reason in the current culture; the fixed text for an automatic cancellation.</summary>
    public static string? CancellationReason(string? reason, bool automatic, IStringLocalizer localizer) =>
        automatic ? localizer["Event_MinimumNotReached"] : reason;
}

/// <summary>Display text of a registration answer.</summary>
public static class EventAnswerFormat
{
    public static string Text(EventAnswer answer, IStringLocalizer localizer) => answer.Type switch
    {
        Bookings.BookingAttributeType.Checkbox => localizer[answer.Value == Bookings.BookingAttributeRules.True ? "Booking_Value_Yes" : "Booking_Value_No"],
        _ => answer.Value,
    };
}
