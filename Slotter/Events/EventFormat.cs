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
}
