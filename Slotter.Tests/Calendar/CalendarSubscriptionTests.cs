using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Bookings;
using Slotter.Calendar;
using Slotter.Data;
using Slotter.Tests.Web;
using IcalCalendar = Ical.Net.Calendar;

namespace Slotter.Tests.Calendar;

/// <summary>Calendar subscription page and feed endpoint through HTTP with the real form mapping.</summary>
public sealed class CalendarSubscriptionTests : IAsyncLifetime
{
    private const string Page = "/account/manage/calendar";
    private SlotterWebFactory _factory = new(new Dictionary<string, string> { ["App:PublicUrl"] = "https://slotter.example.org/" });
    private HttpClient _client = default!;

    public async Task InitializeAsync() => _client = await _factory.SignedInClientAsync("jdoe");

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private async Task<string?> TokenAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Users.AsNoTracking().Where(u => u.UserName == "jdoe").Select(u => u.CalendarFeedToken).SingleAsync();
    }

    private async Task<string> CreateAsync()
    {
        var response = await _client.PostFormAsync(Page, "calendar-create", []);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return (await TokenAsync())!;
    }

    [Fact]
    public async Task Without_a_link_the_page_offers_to_create_one()
    {
        var html = await _client.GetStringAsync(Page);

        Assert.Contains("Create link", html);
        Assert.DoesNotContain("/calendar/", html);
    }

    [Fact]
    public async Task Created_link_is_shown_with_copy_open_reset_and_turn_off()
    {
        var token = await CreateAsync();

        var html = WebUtility.HtmlDecode(await _client.GetStringAsync(Page));

        Assert.Contains($"https://slotter.example.org/calendar/{token}.ics", html);
        Assert.Contains($"webcal://slotter.example.org/calendar/{token}.ics", html);
        Assert.Contains("onclick=\"navigator.clipboard.writeText(document.getElementById('calendar-link').value)\"", html);
        Assert.Contains("data-testid=\"copy-calendar-link\"", html);
        Assert.Contains("id=\"calendar-link\"", html);
        Assert.Contains("Reset link", html);
        Assert.Contains("Turn off", html);
    }

    [Fact]
    public async Task Reset_after_confirmation_replaces_the_link()
    {
        var old = await CreateAsync();
        var confirm = await _client.GetStringAsync($"{Page}?confirm=reset");
        Assert.Contains("The old link stops working", confirm);

        var response = await _client.PostFormAsync($"{Page}?confirm=reset", "calendar-reset", []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var fresh = await TokenAsync();
        Assert.NotNull(fresh);
        Assert.NotEqual(old, fresh);
    }

    [Fact]
    public async Task Turn_off_after_confirmation_deletes_the_link()
    {
        await CreateAsync();

        var response = await _client.PostFormAsync($"{Page}?confirm=turn-off", "calendar-turn-off", []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Null(await TokenAsync());
        Assert.Contains("Create link", await _client.GetStringAsync(Page));
    }

    [Fact]
    public async Task Profile_navigation_has_the_entry()
    {
        Assert.Contains("href=\"account/manage/calendar\"", await _client.GetStringAsync("/account/manage"));
    }

    [Fact]
    public async Task Visitors_are_sent_to_sign_in()
    {
        using var visitor = _factory.Client();

        var response = await visitor.GetAsync(Page);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Feed_is_served_without_sign_in_as_icalendar()
    {
        var token = await CreateAsync();
        int bookingId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userId = await db.Users.Where(u => u.UserName == "jdoe").Select(u => u.Id).SingleAsync();
            var schedule = new Slotter.OpeningHours.OpeningHoursSchedule { Name = "Lab" };
            db.OpeningHoursSchedules.Add(schedule);
            await db.SaveChangesAsync();
            var resource = Slotter.Tests.Bookables.ResourceRulesTests.Valid("Laser cutter", null);
            resource.DefaultScheduleId = schedule.Id;
            db.Resources.Add(resource);
            await db.SaveChangesAsync();
            var booking = new Booking
            {
                UserId = userId, ResourceId = resource.Id, ResourceName = "Laser cutter; large", Start = DateTime.Now.Date.AddDays(1).AddHours(10),
                End = DateTime.Now.Date.AddDays(1).AddHours(11), CreatedAt = DateTime.UtcNow, ScheduledAt = DateTime.UtcNow,
            };
            db.Bookings.Add(booking);
            await db.SaveChangesAsync();
            bookingId = booking.Id;
        }

        using var visitor = _factory.Client();
        var response = await visitor.GetAsync($"/calendar/{token}.ics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/calendar", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType.CharSet);
        Assert.Equal("no-cache", response.Headers.CacheControl!.ToString());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        var calendar = IcalCalendar.Load(await response.Content.ReadAsStringAsync())!;
        var entry = Assert.Single(calendar.Events);
        Assert.Equal("Laser cutter; large", entry.Summary);
        Assert.Equal($"booking-{bookingId}@slotter.example.org", entry.Uid);
        Assert.Equal(new Uri($"https://slotter.example.org/bookings/{bookingId}"), entry.Url);
        Assert.Equal("Slotter – jdoe", calendar.Properties["X-WR-CALNAME"]!.Value);
    }

    [Fact]
    public async Task Head_request_answers_without_content()
    {
        var token = await CreateAsync();
        using var visitor = _factory.Client();

        var found = await visitor.SendAsync(new HttpRequestMessage(HttpMethod.Head, $"/calendar/{token}.ics"));
        var missing = await visitor.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/calendar/unknown.ics"));

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        Assert.Equal("text/calendar", found.Content.Headers.ContentType!.MediaType);
        Assert.Empty(await found.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Theory]
    [InlineData("/calendar/abc.ics", "/calendar/{token}")]
    [InlineData("/Calendar/abc", "/calendar/{token}")]
    [InlineData("/calendar/", "/calendar/")]
    [InlineData("/calendar", "/calendar")]
    [InlineData("/bookings/7", "/bookings/7")]
    public void Token_is_hidden_in_paths(string path, string expected) => Assert.Equal(expected, CalendarFeedEndpoints.HideToken(path));

    [Fact]
    public void Log_enricher_hides_the_token_in_the_request_path()
    {
        var logEvent = new Serilog.Events.LogEvent(DateTimeOffset.UtcNow, Serilog.Events.LogEventLevel.Error, null,
            new Serilog.Events.MessageTemplate("x", []), [new Serilog.Events.LogEventProperty("RequestPath", new Serilog.Events.ScalarValue("/calendar/secret.ics"))]);
        var other = new Serilog.Events.LogEvent(DateTimeOffset.UtcNow, Serilog.Events.LogEventLevel.Error, null,
            new Serilog.Events.MessageTemplate("x", []), [new Serilog.Events.LogEventProperty("RequestPath", new Serilog.Events.ScalarValue("/bookings/7"))]);

        new CalendarFeedTokenEnricher().Enrich(logEvent, null!);
        new CalendarFeedTokenEnricher().Enrich(other, null!);

        Assert.Equal("\"/calendar/{token}\"", logEvent.Properties["RequestPath"].ToString());
        Assert.Equal("\"/bookings/7\"", other.Properties["RequestPath"].ToString());
    }

    [Theory]
    [InlineData("/calendar/unknown.ics")]
    [InlineData("/calendar/unknown")]
    [InlineData("/calendar/.ics")]
    public async Task Invalid_links_are_not_found_without_content(string path)
    {
        await CreateAsync();
        using var visitor = _factory.Client();

        var response = await visitor.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Turned_off_feature_hides_page_entry_and_feeds()
    {
        var token = await CreateAsync();
        _client.Dispose();
        await _factory.DisposeAsync();
        _factory = new SlotterWebFactory(new Dictionary<string, string> { ["CalendarFeeds:Enabled"] = "false" });
        _client = await _factory.SignedInClientAsync("anna");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Users.Where(u => u.UserName == "anna").ExecuteUpdateAsync(s => s.SetProperty(u => u.CalendarFeedToken, token));
        }

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(Page)).StatusCode);
        Assert.DoesNotContain("account/manage/calendar", await _client.GetStringAsync("/account/manage"));
        using var visitor = _factory.Client();
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/calendar/{token}.ics")).StatusCode);
    }

    [Fact]
    public void Base_uri_falls_back_to_the_request_without_a_public_url()
    {
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new Microsoft.AspNetCore.Http.HostString("booking.example.org");
        context.Request.PathBase = "/slotter";

        Assert.Equal(new Uri("https://booking.example.org/slotter/"), CalendarFeedEndpoints.BaseUri(context, new Slotter.Configuration.AppOptions()));
        Assert.Equal(new Uri("https://slotter.example.org/"),
            CalendarFeedEndpoints.BaseUri(context, new Slotter.Configuration.AppOptions { PublicUrl = "https://slotter.example.org" }));
    }
}
