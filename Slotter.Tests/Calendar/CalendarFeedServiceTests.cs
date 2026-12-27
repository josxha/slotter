using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Bookings;
using Slotter.Calendar;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Calendar;

public sealed class CalendarFeedServiceTests : BookingTestBase
{
    private readonly CalendarFeedOptions _options = new();
    private readonly CalendarFeedService _feeds;
    private readonly EventService _events;
    private readonly EventRegistrationService _registrations;

    public CalendarFeedServiceTests()
    {
        var sp = Scope.ServiceProvider;
        _feeds = new CalendarFeedService(sp.GetRequiredService<IDbContextFactory<ApplicationDbContext>>(), sp.GetRequiredService<LocalClock>(),
            Options.Create(_options), sp.GetRequiredService<IEventRecorder>(), Options.Create(new Slotter.Configuration.AppOptions()));
        _events = sp.GetRequiredService<EventService>();
        _registrations = sp.GetRequiredService<EventRegistrationService>();
    }

    private async Task<int> CreateEventAsync(string name, DateTime start, string? responsibleId = null)
    {
        var input = new EventInput(name, null, start, start.AddHours(2), 5, null, responsibleId ?? Assistant.Id, [], new EventRegistrationInput(true));
        var result = await _events.SaveAsync(Admin, null, null, input, null);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Field}")));
        return result.Id!.Value;
    }

    private async Task RegisterAsync(Slotter.Data.ApplicationUser user, int eventId) =>
        Assert.True((await _registrations.RegisterAsync(P(user), eventId, new Dictionary<string, string?>(), true)).Succeeded);

    private async Task<List<CalendarFeedItem>> ItemsAsync(Slotter.Data.ApplicationUser user)
    {
        var token = await _feeds.CreateAsync(user.Id);
        var feed = await _feeds.GetFeedAsync(token!);
        Assert.NotNull(feed);
        return feed.Items.ToList();
    }

    [Fact]
    public async Task Items_are_named_in_the_owners_preferred_language_else_in_the_content_language()
    {
        await InitAsync();
        var input = new EventInput("Laser cutter introduction", null, At(Monday.AddDays(3), "14:00"), At(Monday.AddDays(3), "16:00"), 5, null,
            Assistant.Id, [], new EventRegistrationInput(true))
        {
            Translations = new Dictionary<string, Slotter.Localization.ContentTranslation> { ["de"] = new("Einführung Lasercutter") },
        };
        Assert.True((await _events.SaveAsync(Admin, null, null, input, null)).Succeeded);

        Assert.Equal("Laser cutter introduction", Assert.Single(await ItemsAsync(Assistant)).Name);
        await using (var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            await db.Users.Where(u => u.Id == Assistant.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.PreferredCulture, "de"));
        }

        Assert.Equal("Einführung Lasercutter", Assert.Single(await ItemsAsync(Assistant)).Name);
    }

    [Fact]
    public async Task Create_returns_a_long_random_url_safe_token_and_keeps_it()
    {
        await InitAsync();

        var first = await _feeds.CreateAsync(Jdoe.Id);
        var again = await _feeds.CreateAsync(Jdoe.Id);
        var other = await _feeds.CreateAsync(Anna.Id);

        Assert.NotNull(first);
        Assert.Equal(43, first.Length);
        Assert.Matches("^[A-Za-z0-9_-]+$", first);
        Assert.Equal(first, again);
        Assert.NotEqual(first, other);
        Assert.Equal(first, await _feeds.GetTokenAsync(Jdoe.Id));
    }

    [Fact]
    public async Task Reset_replaces_the_token_and_the_old_one_is_not_found()
    {
        await InitAsync();
        var old = await _feeds.CreateAsync(Jdoe.Id);

        var fresh = await _feeds.ResetAsync(Jdoe.Id);

        Assert.NotEqual(old, fresh);
        Assert.Null(await _feeds.GetFeedAsync(old!));
        Assert.NotNull(await _feeds.GetFeedAsync(fresh!));
    }

    [Fact]
    public async Task Turn_off_deletes_the_link()
    {
        await InitAsync();
        var token = await _feeds.CreateAsync(Jdoe.Id);

        await _feeds.TurnOffAsync(Jdoe.Id);
        await _feeds.TurnOffAsync(Jdoe.Id);

        Assert.Null(await _feeds.GetTokenAsync(Jdoe.Id));
        Assert.Null(await _feeds.GetFeedAsync(token!));
    }

    [Fact]
    public async Task Link_changes_are_recorded_without_the_token()
    {
        await InitAsync();
        var token = await _feeds.CreateAsync(Jdoe.Id);
        await _feeds.CreateAsync(Jdoe.Id);
        var reset = await _feeds.ResetAsync(Jdoe.Id);
        await _feeds.TurnOffAsync(Jdoe.Id);

        await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        var entries = await db.EventLogEntries.AsNoTracking().Where(e => e.Type.StartsWith("CalendarFeed")).OrderBy(e => e.Id).ToListAsync();

        Assert.Equal([EventTypes.Authentication.CalendarFeedCreated, EventTypes.Authentication.CalendarFeedReset, EventTypes.Authentication.CalendarFeedTurnedOff],
            entries.Select(e => e.Type));
        Assert.All(entries, e => Assert.Equal((EventCategory.Authentication, Jdoe.Id, Jdoe.Id), (e.Category, e.ActorUserId, e.SubjectId)));
        var stored = string.Join(" ", entries.SelectMany(e => e.Details.Values));
        Assert.DoesNotContain(token!, stored);
        Assert.DoesNotContain(reset!, stored);
    }

    [Fact]
    public async Task Unknown_empty_and_too_long_tokens_are_not_found()
    {
        await InitAsync();
        await _feeds.CreateAsync(Jdoe.Id);

        Assert.Null(await _feeds.GetFeedAsync(CalendarFeedService.NewToken()));
        Assert.Null(await _feeds.GetFeedAsync(""));
        Assert.Null(await _feeds.GetFeedAsync(new string('a', 65)));
    }

    [Fact]
    public async Task Deactivated_account_is_not_found()
    {
        await InitAsync();
        var token = await _feeds.CreateAsync(Jdoe.Id);
        await using (var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            await db.Users.Where(u => u.Id == Jdoe.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsDeactivated, true));
        }

        Assert.Null(await _feeds.GetFeedAsync(token!));
    }

    [Fact]
    public async Task Turned_off_feature_hides_feeds_and_creates_no_link_but_keeps_existing_ones()
    {
        await InitAsync();
        var token = await _feeds.CreateAsync(Jdoe.Id);
        _options.Enabled = false;

        Assert.Null(await _feeds.GetFeedAsync(token!));
        Assert.Null(await _feeds.CreateAsync(Anna.Id));
        Assert.Null(await _feeds.ResetAsync(Jdoe.Id));
        Assert.Null(await _feeds.GetTokenAsync(Anna.Id));

        _options.Enabled = true;
        Assert.NotNull(await _feeds.GetFeedAsync(token!));
    }

    [Fact]
    public async Task Feed_lists_own_bookings_and_registered_or_responsible_events_once()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var booking = await BookAsync(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), laser);
        await BookAsync(Anna, At(Monday.AddDays(1), "15:00"), At(Monday.AddDays(1), "16:00"), laser);
        await BookAsync(Assistant, Request(Jdoe, At(Monday.AddDays(2), "13:00"), At(Monday.AddDays(2), "14:00"), laser));
        var intro = await CreateEventAsync("Laser introduction", At(Monday.AddDays(3), "16:00"));
        await CreateEventAsync("Resin workshop", At(Monday.AddDays(4), "16:00"));
        var meeting = await CreateEventAsync("Staff meeting", At(Monday.AddDays(5), "16:00"), Jdoe.Id);
        await RegisterAsync(Jdoe, intro);
        await RegisterAsync(Jdoe, meeting);

        var items = await ItemsAsync(Jdoe);

        Assert.Equal(
            [(CalendarFeedItem.Booking, booking, "Laser cutter"), (CalendarFeedItem.Booking, items[1].Id, "Laser cutter"),
                (CalendarFeedItem.Event, intro, "Laser introduction"), (CalendarFeedItem.Event, meeting, "Staff meeting")],
            items.Select(i => (i.Kind, i.Id, i.Name)));
        Assert.Equal((At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00")), (items[0].Start, items[0].End));
        Assert.Equal($"bookings/{booking}", items[0].Path);
        Assert.Equal($"events/{intro}", items[2].Path);
    }

    [Fact]
    public async Task Bookings_made_for_others_are_not_in_the_feed_of_the_booking_user()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await BookAsync(Assistant, Request(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), laser));

        Assert.Empty(await ItemsAsync(Assistant));
    }

    [Fact]
    public async Task Cancelled_items_are_left_out()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var booking = await BookAsync(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), laser);
        var left = await CreateEventAsync("Left workshop", At(Monday.AddDays(3), "16:00"));
        var called = await CreateEventAsync("Called off", At(Monday.AddDays(4), "16:00"), Jdoe.Id);
        await RegisterAsync(Jdoe, left);
        Assert.True((await Bookings.CancelAsync(P(Jdoe), booking)).Succeeded);
        Assert.True((await _registrations.CancelOwnAsync(P(Jdoe), left)).Succeeded);
        await using (var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            var changedAt = await db.Events.Where(e => e.Id == called).Select(e => e.ChangedAt).SingleAsync();
            Assert.True((await _events.CancelAsync(Admin, called, changedAt, "Instructor ill")).Succeeded);
        }

        Assert.Empty(await ItemsAsync(Jdoe));
    }

    [Fact]
    public async Task Feed_holds_items_that_ended_at_most_30_days_ago()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await BookAsync(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), laser);
        var recent = await BookAsync(Jdoe, At(Monday.AddDays(3), "13:00"), At(Monday.AddDays(3), "14:00"), laser);
        F.Time.SetLocal(At(Monday.AddDays(32), "13:30"));

        var item = Assert.Single(await ItemsAsync(Jdoe));

        Assert.Equal(recent, item.Id);
    }

    [Fact]
    public async Task Changed_booking_keeps_its_id_and_shows_the_new_time()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var booking = await BookAsync(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), laser);
        var before = Assert.Single(await ItemsAsync(Jdoe));
        F.Time.Advance(TimeSpan.FromMinutes(5));

        Assert.True((await ChangeAsync(AdminUser, booking, Request(Jdoe, At(Monday.AddDays(1), "15:00"), At(Monday.AddDays(1), "16:00"), laser))).Succeeded);

        var after = Assert.Single(await ItemsAsync(Jdoe));
        Assert.Equal(before.Id, after.Id);
        Assert.Equal(At(Monday.AddDays(1), "15:00"), after.Start);
        Assert.True(after.LastModifiedUtc > before.LastModifiedUtc);
    }

    [Fact]
    public async Task Entries_have_absolute_links_utc_times_and_uids_on_the_instance_host()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var booking = await BookAsync(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), laser);
        var feed = await _feeds.GetFeedAsync((await _feeds.CreateAsync(Jdoe.Id))!);

        var entry = Assert.Single(_feeds.Entries(feed!, new Uri("https://slotter.example.org/base/")));

        Assert.Equal($"booking-{booking}@slotter.example.org", entry.Uid);
        Assert.Equal($"https://slotter.example.org/base/bookings/{booking}", entry.Url);
        Assert.Equal(new DateTime(2027, 1, 5, 12, 0, 0, DateTimeKind.Utc), entry.StartUtc); // Berlin is UTC+1 in January
        Assert.Equal(DateTimeKind.Utc, entry.LastModifiedUtc.Kind);
        Assert.Equal("jdoe", feed!.UserName);
    }

    [Theory]
    [InlineData("2027-07-05 13:00", "2027-07-05 11:00")] // summer time, UTC+2
    [InlineData("2027-03-28 02:30", "2027-03-28 01:00")] // in the spring gap: first valid time after it, 03:00
    [InlineData("2027-10-31 02:30", "2027-10-31 01:30")] // ambiguous autumn hour: standard time
    public void Local_times_convert_to_utc_in_the_installation_zone(string local, string utc)
    {
        Assert.Equal(DateTime.SpecifyKind(DateTime.Parse(utc), DateTimeKind.Utc), _feeds.ToUtc(DateTime.Parse(local)));
    }
}
