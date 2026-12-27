using Slotter.Bookings;

namespace Slotter.Tests;

/// <summary>Assignments that create booking fields when a resource or group is saved.</summary>
public static class TestFields
{
    /// <summary>Assignments that create <paramref name="fields"/>; a field without name is named by its label.</summary>
    public static List<BookingFieldAssignment> Assign(params BookingField[] fields) => fields.Select(f =>
    {
        f.Name = f.Name.Length == 0 ? f.Label : f.Name;
        f.NormalizedName = Slotter.Bookables.Resource.Normalize(f.Name);
        return BookingFieldAssignment.New(f);
    }).ToList();
}
