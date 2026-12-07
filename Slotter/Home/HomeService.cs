using System.Security.Claims;
using Slotter.Bookings;
using Slotter.Events;

namespace Slotter.Home;

/// <summary>Combines bookings and events for the home page agenda.</summary>
public sealed class HomeService(BookingService bookings, EventRegistrationService events, LocalClock clock)
{
    /// <summary>
    /// Bookings and events of <paramref name="user"/> in the next <see cref="HomeAgenda.Days"/> days, by day. Open events are those without own
    /// registration that have not started. An event the user holds a booking for (as responsible) is listed only as that booking.
    /// </summary>
    public async Task<List<AgendaDay>> GetAgendaAsync(ClaimsPrincipal user, CancellationToken ct = default)
    {
        var now = clock.Now;
        var today = DateOnly.FromDateTime(now);
        var mine = await bookings.GetMineAsync(user, includeCancelled: false, HomeAgenda.Until(now), ct);
        var booked = mine.Where(b => b.Event is not null).Select(b => b.Event!.Id).ToHashSet();
        var items = mine
            .Select(b => new AgendaItem(AgendaKind.Booking, b.Event?.Name ?? string.Join(", ", b.Resources), b.Start, b.End, $"bookings/{b.Id}",
                b.Event is null ? null : string.Join(", ", b.Resources)))
            .ToList();
        var overview = await events.GetOverviewAsync(user, new EventOverviewFilter(today, today.AddDays(HomeAgenda.Days - 1)), ct);
        items.AddRange(overview
            .Where(e => !booked.Contains(e.Id)
                        && (e.Registration == EventRegistrationStatus.Registered || (e.Registration is null && e.Start > now)))
            .Select(e => new AgendaItem(e.Registration is null ? AgendaKind.Open : AgendaKind.Registered, e.Name, e.Start, e.End, $"events/{e.Id}",
                FreePlaces: e.Registration is null ? e.FreePlaces : null)));
        return HomeAgenda.Build(items, now);
    }

    /// <summary>Events visitors who are not signed in may see, in the next <see cref="HomeAgenda.Days"/> days, by day.</summary>
    public async Task<List<AgendaDay>> GetPublicAgendaAsync(CancellationToken ct = default)
    {
        var now = clock.Now;
        var list = await events.GetPublicUpcomingAsync(HomeAgenda.Until(now), ct);
        return HomeAgenda.Build(list.Select(e => new AgendaItem(AgendaKind.Open, e.Name, e.Start, e.End, $"events/{e.Id}", FreePlaces: e.FreePlaces)), now);
    }
}
