using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Calendar;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.OpeningHours;
using IcalCalendar = Ical.Net.Calendar;
using IcalEvent = Ical.Net.CalendarComponents.CalendarEvent;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Calendar subscription links through <see cref="CalendarFeedService"/>; feeds are requested over HTTP without signing in and parsed
/// as iCalendar. Today is Monday 2030-01-14 09:00; resources are open every day 06:00–22:00.
/// </summary>
[Binding]
[Scope(Feature = "calendar-feed")]
public sealed class CalendarFeedSteps(SlotterDriver driver)
{
    private const string Laser = "Laser cutter";

    private readonly Dictionary<string, string> _tokens = [];
    private string? _oldToken;
    private int _booking;
    private int _recent;
    private string? _uidBefore;
    private HttpResponseMessage? _response;
    private string _body = "";

    private CalendarFeedService Feeds(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<CalendarFeedService>();

    private async Task UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }
    }

    private async Task ResourceAsync()
    {
        if (driver.ResourceNames.Contains(Laser))
        {
            return;
        }

        var schedule = new OpeningHoursSchedule { Name = "Every day" };
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 6 * 60, EndMinute = 22 * 60 });
        }

        var scheduleId = await driver.CreateScheduleAsync(schedule);
        await driver.CreateResourceAsync(Laser, configure: r => r.DefaultScheduleId = scheduleId);
    }

    private DateTime At(string time, int offset) => driver.Day(offset, 0) + TimeSpan.Parse(time);

    private async Task<string> CreateLinkAsync(string userName)
    {
        await UserAsync(userName);
        using var scope = driver.Server.Services.CreateScope();
        var token = await Feeds(scope).CreateAsync(driver.User(userName).Id);
        Assert.NotNull(token);
        return _tokens[userName] = token;
    }

    private async Task<int> EventAsync(string name, int inDays, string? responsible = null) =>
        await driver.CreateEventAsync(new EventInput(name, null, At("14:00", inDays), At("16:00", inDays), null, null,
            responsible is null ? await driver.AdminIdAsync() : driver.User(responsible).Id, [], new EventRegistrationInput(true)));

    private async Task RequestAsync(string token)
    {
        using var client = driver.HttpClient();
        _response = await client.GetAsync($"/calendar/{token}.ics");
        _body = await _response.Content.ReadAsStringAsync();
    }

    private List<IcalEvent> Entries()
    {
        Assert.Equal(HttpStatusCode.OK, _response!.StatusCode);
        Assert.Equal("text/calendar", _response.Content.Headers.ContentType!.MediaType);
        return IcalCalendar.Load(_body)!.Events.ToList();
    }

    private DateTime Utc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(local, TimeZoneInfo.FindSystemTimeZoneById(SlotterServer.TimeZone));

    // --- Links ---

    [Given(@"^""(\w+)"" created a subscription link$")]
    public async Task CreatedLink(string userName) => await CreateLinkAsync(userName);

    [Given(@"^""(\w+)"" and ""(\w+)"" created a subscription link$")]
    public async Task BothCreatedLinks(string first, string second)
    {
        await CreateLinkAsync(first);
        await CreateLinkAsync(second);
    }

    [When(@"^""(\w+)"" creates a subscription link$")]
    public async Task CreatesLink(string userName) => await CreateLinkAsync(userName);

    [Given(@"^""(\w+)"" has a subscription link from before$")]
    public async Task LinkFromBefore(string userName)
    {
        await UserAsync(userName);
        var token = CalendarFeedService.NewToken();
        await driver.UpdateUserAsync(userName, u => u.CalendarFeedToken = token);
        _tokens[userName] = token;
    }

    [Given(@"^""(\w+)"" reset the subscription link$")]
    public async Task ResetLink(string userName)
    {
        _oldToken = await CreateLinkAsync(userName);
        using var scope = driver.Server.Services.CreateScope();
        _tokens[userName] = (await Feeds(scope).ResetAsync(driver.User(userName).Id))!;
    }

    [Given(@"^the account of ""(\w+)"" with a subscription link is deactivated$")]
    public async Task DeactivatedWithLink(string userName)
    {
        await CreateLinkAsync(userName);
        await driver.UpdateUserAsync(userName, u => u.IsDeactivated = true);
    }

    [Then(@"^the two links differ$")]
    public void LinksDiffer()
    {
        Assert.Equal(2, _tokens.Values.Distinct().Count());
        Assert.All(_tokens.Values, t => Assert.True(t.Length >= 22, "A token holds at least 128 bits."));
    }

    // --- Requests ---

    [When(@"^the link is requested(?: without signing in)?$")]
    public async Task LinkRequested() => await RequestAsync(_tokens.Values.Single());

    [When(@"^the old link is requested$")]
    public async Task OldLinkRequested() => await RequestAsync(_oldToken!);

    [When(@"^the subscription link of ""(\w+)"" is requested$")]
    public async Task LinkOfRequested(string userName) =>
        await RequestAsync(_tokens.TryGetValue(userName, out var token) ? token : await CreateLinkAsync(userName));

    [Then(@"^an iCalendar file with the items of ""(\w+)"" is returned$")]
    public void ItemsReturned(string userName)
    {
        Assert.Empty(Entries());
        Assert.Contains($"X-WR-CALNAME:Slotter – {userName}", _body);
    }

    [Then(@"^""not found"" is returned$")]
    public void NotFound()
    {
        Assert.Equal(HttpStatusCode.NotFound, _response!.StatusCode);
        Assert.Empty(_body);
    }

    // --- Content ---

    [Given(@"^""(\w+)"" has a booking of ""Laser cutter"" tomorrow (\d\d:\d\d)–(\d\d:\d\d) and is registered for ""([^""]+)"" in (\d+) days$")]
    public async Task BookingAndRegistration(string userName, string start, string end, string name, int inDays)
    {
        await UserAsync(userName);
        await ResourceAsync();
        await driver.BookAsync(userName, Laser, At(start, 1), At(end, 1));
        await driver.RegisterAsync(userName, await EventAsync(name, inDays));
    }

    [Then(@"^the feed has an entry ""Laser cutter"" tomorrow (\d\d:\d\d)–(\d\d:\d\d) and an entry ""([^""]+)"" with a link to its event page$")]
    public void EntriesOfBookingAndEvent(string start, string end, string name)
    {
        var entries = Entries();
        var booking = Assert.Single(entries, e => e.Summary == Laser);
        Assert.Equal((Utc(At(start, 1)), Utc(At(end, 1))), (booking.DtStart!.AsUtc, booking.DtEnd!.AsUtc));
        var item = Assert.Single(entries, e => e.Summary == name);
        Assert.Matches(@"^https://slotter\.example\.org/events/\d+$", item.Url!.ToString());
    }

    [Given(@"^""(\w+)"" is responsible for ""([^""]+)"" and registered for it$")]
    public async Task ResponsibleAndRegistered(string userName, string name)
    {
        await UserAsync(userName);
        await driver.RegisterAsync(userName, await EventAsync(name, 3, userName));
    }

    [Then(@"^the feed has one entry ""([^""]+)""$")]
    public void OneEntry(string name) => Assert.Equal([name], Entries().Select(e => e.Summary));

    [Given(@"^""(\w+)"" booked ""Laser cutter"" for ""(\w+)"" tomorrow$")]
    public async Task BookedFor(string staff, string userName)
    {
        await driver.CreateUserAsync(staff, [Permissions.BookResources, Permissions.BookForOthers], act: false);
        await UserAsync(userName);
        await ResourceAsync();
        await driver.BookAsync(userName, Laser, At("13:00", 1), At("14:00", 1), bookedBy: staff);
    }

    [Then(@"^the feed has no entry ""([^""]+)""$")]
    public void NoEntry(string name) => Assert.DoesNotContain(Entries(), e => e.Summary == name);

    [Given(@"^""(\w+)"" has a booking that ended 31 days ago and one that ended 29 days ago$")]
    public async Task OldAndRecentBookings(string userName)
    {
        await UserAsync(userName);
        await ResourceAsync();
        await driver.BookAsync(userName, Laser, At("08:00", -31), At("09:00", -31));
        _recent = await driver.BookAsync(userName, Laser, At("08:00", -29), At("09:00", -29));
    }

    [Then(@"^the feed has only the booking that ended 29 days ago$")]
    public void OnlyRecent()
    {
        var entry = Assert.Single(Entries());
        Assert.Equal($"https://slotter.example.org/bookings/{_recent}", entry.Url!.ToString());
    }

    [Given(@"^the booking of ""(\w+)"" was moved to (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BookingMoved(string userName, string start, string end)
    {
        await UserAsync(userName);
        await ResourceAsync();
        _booking = await driver.BookAsync(userName, Laser, At("10:00", 1), At("11:00", 1));
        await RequestAsync(await CreateLinkAsync(userName));
        _uidBefore = Assert.Single(Entries()).Uid;
        using var scope = driver.Server.Services.CreateScope();
        var bookings = scope.ServiceProvider.GetRequiredService<BookingService>();
        await using var db = await driver.DbAsync();
        var changedAt = await db.Bookings.Where(b => b.Id == _booking).Select(b => b.ChangedAt).SingleAsync();
        var result = await bookings.ChangeAsync(await driver.AdminAsync(), _booking, changedAt,
            new BookingRequest(driver.User(userName).Id, At(start, 1), At(end, 1), driver.Resource(Laser), [], null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    [Then(@"^the entry of the booking has the same identifier as before and reads (\d\d:\d\d)–(\d\d:\d\d)$")]
    public void SameIdentifier(string start, string end)
    {
        var entry = Assert.Single(Entries());
        Assert.Equal(_uidBefore, entry.Uid);
        Assert.Equal((Utc(At(start, 1)), Utc(At(end, 1))), (entry.DtStart!.AsUtc, entry.DtEnd!.AsUtc));
    }

    [Given(@"^""(\w+)"" cancelled the booking of ""Laser cutter""$")]
    public async Task CancelledBooking(string userName)
    {
        await UserAsync(userName);
        await ResourceAsync();
        var id = await driver.BookAsync(userName, Laser, At("10:00", 1), At("11:00", 1));
        using var scope = driver.Server.Services.CreateScope();
        Assert.True((await scope.ServiceProvider.GetRequiredService<BookingService>().CancelAsync(driver.Principal(userName), id)).Succeeded);
    }

    // --- Events ---

    [Then(@"^an event ""calendar subscription link created"" with ""(\w+)"" as actor is recorded$")]
    public async Task LinkCreatedRecorded(string userName)
    {
        await using var db = await driver.DbAsync();
        var entry = await db.EventLogEntries.AsNoTracking().SingleAsync(e => e.Type == EventTypes.Authentication.CalendarFeedCreated);
        Assert.Equal((EventCategory.Authentication, driver.User(userName).Id), (entry.Category, entry.ActorUserId));
        Assert.DoesNotContain(_tokens[userName], string.Join(" ", entry.Details.Values));
    }
}
