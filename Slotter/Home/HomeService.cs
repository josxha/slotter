using System.Security.Claims;
using Slotter.Bookings;
using Slotter.Events;

namespace Slotter.Home;

/// <summary>Combines bookings and events for the home page agenda.</summary>
public sealed class HomeService(BookingService bookings, EventRegistrationService events, LocalClock clock)
{
    /// <summary>Bookings and events of <paramref name="user"/> in the next <see cref="HomeAgenda.Days"/> days, by day.</summary>
    public async Task<List<AgendaDay>> GetAgendaAsync(ClaimsPrincipal user, CancellationToken ct = default)
    {
        var now = clock.Now;
        var today = DateOnly.FromDateTime(now);
        var items = new List<AgendaItem>();
        items.AddRange((await bookings.GetMineAsync(user, includeCancelled: false, ct))
            .Select(b => new AgendaItem(AgendaKind.Booking, b.Event?.Name ?? string.Join(", ", b.Resources), b.Start, b.End, $"bookings/{b.Id}",
                b.Event is null ? null : string.Join(", ", b.Resources))));
        var overview = await events.GetOverviewAsync(user, new EventOverviewFilter(today, today.AddDays(HomeAgenda.Days - 1)), ct);
        items.AddRange(overview
            .Where(e => e.Registration is null or EventRegistrationStatus.Registered)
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
