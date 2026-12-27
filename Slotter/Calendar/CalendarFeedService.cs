using System.Globalization;
using Slotter.Localization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;

namespace Slotter.Calendar;

/// <summary>An own booking or event in a calendar feed, in the installation's local time.</summary>
public sealed record CalendarFeedItem(string Kind, int Id, string Name, DateTime Start, DateTime End, DateTime LastModifiedUtc)
{
    public const string Booking = "booking";
    public const string Event = "event";

    /// <summary>Relative path of the item's page.</summary>
    public string Path => Kind == Booking ? $"bookings/{Id}" : $"events/{Id}";
}

/// <summary>Items of one subscription link and the user name of its owner.</summary>
public sealed record CalendarFeed(string UserName, IReadOnlyList<CalendarFeedItem> Items);

/// <summary>Subscription links (<c>/calendar/{token}.ics</c>) and the items of their feeds.</summary>
public sealed class CalendarFeedService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    LocalClock clock,
    IOptions<CalendarFeedOptions> options,
    IEventRecorder events,
    IOptions<Configuration.AppOptions> app)
{
    /// <summary>Items that ended at most this many days ago are in the feed.</summary>
    public const int PastDays = 30;

    /// <summary>Random bytes of a token: 256 bits, 43 characters in Base64url.</summary>
    private const int TokenBytes = 32;

    public bool Enabled => options.Value.Enabled;

    /// <summary>The token of <paramref name="userId"/>'s link; null without a link.</summary>
    public async Task<string?> GetTokenAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.CalendarFeedToken).SingleOrDefaultAsync(ct);
    }

    /// <summary>Creates a link if there is none and returns its token; null while the feature is off.</summary>
    public async Task<string?> CreateAsync(string userId, CancellationToken ct = default) =>
        await SetAsync(userId, replace: false, EventTypes.Authentication.CalendarFeedCreated, ct);

    /// <summary>Replaces the link with a new one; the old link stops working. Null while the feature is off.</summary>
    public async Task<string?> ResetAsync(string userId, CancellationToken ct = default) =>
        await SetAsync(userId, replace: true, EventTypes.Authentication.CalendarFeedReset, ct);

    /// <summary>Deletes the link. Allowed also while the feature is off.</summary>
    public async Task TurnOffAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (user?.CalendarFeedToken is null)
        {
            return;
        }

        user.CalendarFeedToken = null;
        await db.SaveChangesAsync(ct);
        await RecordAsync(user, EventTypes.Authentication.CalendarFeedTurnedOff, ct);
    }

    /// <summary>
    /// The feed of <paramref name="token"/>: own uncancelled bookings and the scheduled events the owner is registered for or
    /// responsible for, from <see cref="PastDays"/> days ago on. Null for an unknown token, a deactivated account or while the feature is off.
    /// </summary>
    public async Task<CalendarFeed?> GetFeedAsync(string token, CancellationToken ct = default)
    {
        if (!Enabled || token.Length is 0 or > ApplicationUser.CalendarFeedTokenMaxLength)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var owner = await db.Users.AsNoTracking()
            .Where(u => u.CalendarFeedToken == token && !u.IsDeactivated)
            .Select(u => new { u.Id, u.UserName, u.PreferredCulture })
            .SingleOrDefaultAsync(ct);
        if (owner is null)
        {
            return null;
        }

        // Names in the owner's preferred language, else the content language; the request comes from a calendar app.
        using var culture = CultureScope.Use(LocalizationExtensions.Supported(owner.PreferredCulture)
                                             ?? CultureInfo.GetCultureInfo(app.Value.ContentLanguage));
        var from = clock.Now.AddDays(-PastDays);
        var bookings = (await db.Bookings.AsNoTracking()
            .Where(b => b.UserId == owner.Id && b.EventId == null && b.CancelledAt == null && b.End >= from)
            .ToListAsync(ct))
            .Select(b => new CalendarFeedItem(CalendarFeedItem.Booking, b.Id, BookingFormat.ResourceName(b), b.Start, b.End, b.ChangedAt ?? b.CreatedAt))
            .ToList();
        var registered = db.EventRegistrations
            .Where(r => r.UserId == owner.Id && r.Status == EventRegistrationStatus.Registered)
            .Select(r => r.EventId);
        var eventItems = (await db.Events.AsNoTracking()
            .Where(e => e.Status == EventStatus.Scheduled && e.End >= from && (e.ResponsibleUserId == owner.Id || registered.Contains(e.Id)))
            .ToListAsync(ct))
            .Select(e => new CalendarFeedItem(CalendarFeedItem.Event, e.Id, e.LocalName(), e.Start, e.End, e.ChangedAt))
            .ToList();
        var items = bookings.Concat(eventItems).OrderBy(i => i.Start).ThenBy(i => i.Kind).ThenBy(i => i.Id).ToList();
        return new CalendarFeed(owner.UserName ?? owner.Id, items);
    }

    /// <summary>Feed entries with absolute links and UTC times; <paramref name="baseUri"/> ends with a slash.</summary>
    public IEnumerable<CalendarFeedEntry> Entries(CalendarFeed feed, Uri baseUri) =>
        feed.Items.Select(i => new CalendarFeedEntry(
            $"{i.Kind}-{i.Id}@{baseUri.Host}",
            i.Name,
            ToUtc(i.Start),
            ToUtc(i.End),
            DateTime.SpecifyKind(i.LastModifiedUtc, DateTimeKind.Utc),
            new Uri(baseUri, i.Path).AbsoluteUri));

    /// <summary>A local wall-clock time as UTC; a time in a daylight saving gap counts as the first valid time after it.</summary>
    public DateTime ToUtc(DateTime local)
    {
        var zone = clock.Zone;
        var time = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(time))
        {
            time = time.AddMinutes(15);
        }

        return TimeZoneInfo.ConvertTimeToUtc(time, zone);
    }

    private async Task<string?> SetAsync(string userId, bool replace, string type, CancellationToken ct)
    {
        if (!Enabled)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return null;
        }

        if (user.CalendarFeedToken is { } existing && !replace)
        {
            return existing;
        }

        user.CalendarFeedToken = NewToken();
        await db.SaveChangesAsync(ct);
        await RecordAsync(user, type, ct);
        return user.CalendarFeedToken;
    }

    /// <summary>A new random token, URL-safe without padding.</summary>
    public static string NewToken() => Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenBytes));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private Task RecordAsync(ApplicationUser user, string type, CancellationToken ct) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Authentication, type, EventActor.From(user),
            EventSubject.User(user)), ct);
}
