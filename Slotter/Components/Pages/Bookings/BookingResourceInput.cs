using Slotter.Bookables;
using Slotter.Bookings;

namespace Slotter.Components.Pages.Bookings;

/// <summary>The resource of the booking input with the selected option values.</summary>
public sealed class BookingResourceInput(Resource resource)
{
    public Resource Resource { get; } = resource;

    /// <summary>Option id → selected value id.</summary>
    public Dictionary<int, int?> Values { get; } = [];

    public List<int> ValueIds() => Values.Values.OfType<int>().ToList();
}
