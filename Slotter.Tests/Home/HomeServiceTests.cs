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

    private async Task<int> CreateEventAsync(string name, DateTime start, EventRegistrationInput registration, int places = 5,
        params EventResourceInput[] resources)
    {
        var input = new EventInput(name, null, start, start.AddHours(2), places, null, Assistant.Id, resources, registration);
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

    [Fact]
    public async Task Running_events_are_not_open_and_full_events_show_no_free_places()
    {
        await InitAsync();
        var running = await CreateEventAsync("Running workshop", At(Monday.AddDays(1), "10:00"), new EventRegistrationInput(true));
        var full = await CreateEventAsync("Full workshop", At(Monday.AddDays(2), "10:00"), new EventRegistrationInput(true), places: 1);
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), running, new Dictionary<string, string?>(), true)).Succeeded);
        Assert.True((await _registrations.RegisterAsync(P(Anna), full, new Dictionary<string, string?>(), true)).Succeeded);
        F.Time.SetLocal(At(Monday.AddDays(1), "11:00"));

        var jdoe = (await _home.GetAgendaAsync(P(Jdoe))).SelectMany(d => d.Items).ToList();
        var ben = (await _home.GetAgendaAsync(P(Ben))).SelectMany(d => d.Items).ToList();

        Assert.Equal([("Running workshop", AgendaKind.Registered, (int?)null), ("Full workshop", AgendaKind.Open, 0)],
            jdoe.Select(i => (i.Title, i.Kind, i.FreePlaces)));
        Assert.Equal([("Full workshop", AgendaKind.Open, (int?)0)], ben.Select(i => (i.Title, i.Kind, i.FreePlaces)));
    }

    [Fact]
    public async Task Responsible_user_sees_the_event_once_as_responsible()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Instances = 2);
        var intro = await CreateEventAsync("Laser introduction", At(Monday.AddDays(3), "16:00"), new EventRegistrationInput(true),
            resources: new EventResourceInput(laser, EventResourceMode.Use, 2));
        await CreateEventAsync("Staff meeting", At(Monday.AddDays(4), "16:00"), new EventRegistrationInput(false));
        Assert.True((await _registrations.RegisterAsync(P(Assistant), intro, new Dictionary<string, string?>(), true)).Succeeded);

        var items = (await _home.GetAgendaAsync(P(Assistant))).SelectMany(d => d.Items).ToList();

        Assert.Equal([("Laser introduction", AgendaKind.Responsible, $"events/{intro}", (int?)4), ("Staff meeting", AgendaKind.Responsible, items[1].Link, null)],
            items.Select(i => (i.Title, i.Kind, i.Link, i.FreePlaces)));
    }

    [Fact]
    public async Task Cancelled_and_ended_events_of_the_responsible_user_are_not_listed()
    {
        await InitAsync();
        await CreateEventAsync("Morning session", At(Monday, "10:00"), new EventRegistrationInput(false));
        var cancelled = await CreateEventAsync("Cancelled session", At(Monday.AddDays(2), "10:00"), new EventRegistrationInput(false));
        Assert.True((await _events.CancelAsync(Admin, cancelled, (await _events.GetAsync(Admin, cancelled))!.ChangedAt, "Ill")).Succeeded);
        F.Time.SetLocal(At(Monday, "12:00"));

        Assert.Empty(await _home.GetAgendaAsync(P(Assistant)));
    }

    [Fact]
    public async Task Bookings_of_other_users_are_not_listed()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Instances = 3);
        await BookAsync(Anna, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), laser);
        await BookAsync(Assistant, Request(Jdoe, At(Monday.AddDays(1), "15:00"), At(Monday.AddDays(1), "16:00"), laser));

        Assert.Empty(await _home.GetAgendaAsync(P(Assistant)));
        Assert.Equal([At(Monday.AddDays(1), "15:00")], (await _home.GetAgendaAsync(P(Jdoe))).SelectMany(d => d.Items).Select(i => i.Start));
    }
}
