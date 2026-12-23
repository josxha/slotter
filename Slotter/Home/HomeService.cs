using System.Security.Claims;
using Slotter.Bookings;
using Slotter.Events;

namespace Slotter.Home;

/// <summary>Combines bookings and events for the home page agenda.</summary>
public sealed class HomeService(BookingService bookings, EventRegistrationService events, LocalClock clock)
{
    /// <summary>
    /// Bookings and events of <paramref name="user"/> in the next <see cref="HomeAgenda.Days"/> days, by day. Open events are those without own
    /// registration that have not started. An event the user is responsible for is listed once, as responsible.
    /// </summary>
    public async Task<List<AgendaDay>> GetAgendaAsync(ClaimsPrincipal user, CancellationToken ct = default)
    {
        var now = clock.Now;
        var today = DateOnly.FromDateTime(now);
        var until = HomeAgenda.Until(now);
        var items = (await bookings.GetMineAsync(user, includeCancelled: false, until, ct))
            .Select(b => new AgendaItem(AgendaKind.Booking, b.Resource, b.Start, b.End, $"bookings/{b.Id}"))
            .ToList();
        var responsible = await events.GetResponsibleAsync(user, until, ct);
        items.AddRange(responsible.Select(e => new AgendaItem(AgendaKind.Responsible, e.Name, e.Start, e.End, $"events/{e.Id}",
            FreePlaces: e.FreePlaces)));
        var listed = responsible.Select(e => e.Id).ToHashSet();
        var overview = await events.GetOverviewAsync(user, new EventOverviewFilter(today, today.AddDays(HomeAgenda.Days - 1)), ct);
        items.AddRange(overview
            .Where(e => !listed.Contains(e.Id)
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
