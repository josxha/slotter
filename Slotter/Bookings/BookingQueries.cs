namespace Slotter.Bookings;

/// <summary>A booking with the interval it takes its resource (<see cref="Booking.OccupiedEnd"/>), for conflict and calendar queries.</summary>
public sealed class OccupiedBooking
{
    public int Id { get; init; }

    public int? ResourceId { get; init; }

    public DateTime Start { get; init; }

    public DateTime End { get; init; }

    public string? UserId { get; init; }

    public int? EventId { get; init; }
}

public static class BookingQueries
{
    /// <summary>Query form of <see cref="Booking.OccupiedEnd"/>: an early return of a loan ends the occupied interval.</summary>
    public static IQueryable<OccupiedBooking> Occupied(this IQueryable<Booking> bookings) =>
        bookings.Select(b => new OccupiedBooking
        {
            Id = b.Id, ResourceId = b.ResourceId, Start = b.Start, UserId = b.UserId, EventId = b.EventId,
            End = b.ReturnedAt != null && b.ReturnedAt < b.End ? b.ReturnedAt.Value : b.End,
        });
}
