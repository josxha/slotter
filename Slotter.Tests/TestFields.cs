using Slotter.Bookings;

namespace Slotter.Tests;

/// <summary>Assignments that create booking fields when a resource or group is saved.</summary>
public static class TestFields
{
    public static List<BookingFieldAssignment> Assign(params BookingField[] fields) => fields.Select(BookingFieldAssignment.New).ToList();
}
