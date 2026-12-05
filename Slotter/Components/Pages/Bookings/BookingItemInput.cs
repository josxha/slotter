using Slotter.Bookables;
using Slotter.Bookings;

namespace Slotter.Components.Pages.Bookings;

/// <summary>A resource in the booking input with the selected option values.</summary>
public sealed class BookingItemInput(Resource resource)
{
    public Resource Resource { get; } = resource;

    /// <summary>Option id → selected value id.</summary>
    public Dictionary<int, int?> Values { get; } = [];

    public BookingRequestItem ToRequest() => new(Resource.Id, Values.Values.OfType<int>().ToList());
}
