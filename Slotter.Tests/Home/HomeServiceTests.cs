using Microsoft.Extensions.DependencyInjection;
using Slotter.Events;
using Slotter.Home;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Home;

public sealed class HomeServiceTests : BookingTestBase
{
    private readonly HomeService _home;
    private readonly EventService _events;
    private readonly EventRegistrationService _registrations;

    public HomeServiceTests()
    {
        _home = Scope.ServiceProvider.GetRequiredService<HomeService>();
        _events = Scope.ServiceProvider.GetRequiredService<EventService>();
        _registrations = Scope.ServiceProvider.GetRequiredService<EventRegistrationService>();
    }

    private async Task<int> CreateEventAsync(string name, DateTime start, EventRegistrationInput registration)
    {
        var input = new EventInput(name, null, start, start.AddHours(2), 5, null, Assistant.Id, [], registration);
        var result = await _events.SaveAsync(Admin, null, null, input, null);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Field}")));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Agenda_lists_own_bookings_registrations_and_open_events()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await BookAsync(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), laser);
        await BookAsync(Jdoe, At(Monday.AddDays(29), "13:00"), At(Monday.AddDays(29), "14:00"), laser);
        await BookAsync(Anna, At(Monday.AddDays(2), "13:00"), At(Monday.AddDays(2), "14:00"), laser);
        var intro = await CreateEventAsync("Laser introduction", At(Monday.AddDays(3), "16:00"), new EventRegistrationInput(true));
        await CreateEventAsync("Resin workshop", At(Monday.AddDays(10), "16:00"), new EventRegistrationInput(true));
        await CreateEventAsync("Staff training", At(Monday.AddDays(5), "16:00"),
            new EventRegistrationInput(true, EventRegistrationAccess.Roles, [StaffRole]));
        var cancelled = await CreateEventAsync("Cancelled registration", At(Monday.AddDays(6), "16:00"), new EventRegistrationInput(true));
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), intro, new Dictionary<string, string?>(), true)).Succeeded);
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), cancelled, new Dictionary<string, string?>(), true)).Succeeded);
        Assert.True((await _registrations.CancelOwnAsync(P(Jdoe), cancelled)).Succeeded);

        var agenda = await _home.GetAgendaAsync(P(Jdoe));

        Assert.Equal([("Laser cutter", AgendaKind.Booking), ("Laser introduction", AgendaKind.Registered), ("Resin workshop", AgendaKind.Open)],
            agenda.SelectMany(d => d.Items).Select(i => (i.Title, i.Kind)));
        Assert.Equal(DateOnly.FromDateTime(Monday.AddDays(1)), agenda[0].Date);
    }

    [Fact]
    public async Task Visitors_see_upcoming_events_open_to_all_signed_in_users()
    {
        await InitAsync();
        await CreateEventAsync("Open workshop", At(Monday.AddDays(7), "16:00"), new EventRegistrationInput(true));
        await CreateEventAsync("Staff training", At(Monday.AddDays(7), "18:00"),
            new EventRegistrationInput(true, EventRegistrationAccess.Roles, [StaffRole]));
        await CreateEventAsync("No registration", At(Monday.AddDays(8), "16:00"), new EventRegistrationInput(false));

        var item = Assert.Single((await _home.GetPublicAgendaAsync()).SelectMany(d => d.Items));

        Assert.Equal(("Open workshop", AgendaKind.Open, (int?)5), (item.Title, item.Kind, item.FreePlaces));
    }
}
