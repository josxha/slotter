using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.OpeningHours;

namespace Slotter.EventLog;

/// <summary>Filter for <see cref="EventLogQueryService.SearchAsync"/>. Dates are inclusive and in the local time zone.</summary>
public sealed record EventFilter(
    DateOnly? From = null,
    DateOnly? To = null,
    string? UserId = null,
    IReadOnlyCollection<EventCategory>? Categories = null,
    EventLevel MinimumLevel = EventLevel.Information);

public sealed record EventPage(IReadOnlyList<EventLogEntry> Items, int TotalCount);

public sealed record EventUser(string Id, string UserName, string? FullName);

/// <summary>Reads the event log. Every method requires <see cref="Permissions.ViewEventLog"/>.</summary>
public sealed class EventLogQueryService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissionStore,
    IOptions<OpeningHoursOptions> timeZoneOptions)
{
    public const int PageSize = 50;

    private readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneOptions.Value.TimeZone);

    public TimeZoneInfo TimeZone => _timeZone;

    /// <summary>Events matching <paramref name="filter"/>, newest first. <paramref name="page"/> starts at 0.</summary>
    public async Task<EventPage> SearchAsync(ClaimsPrincipal actor, EventFilter filter, int page, int pageSize = PageSize, CancellationToken ct = default)
    {
        if (!await IsPermittedAsync(actor, ct))
        {
            return new EventPage([], 0);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = Apply(db.EventLogEntries.AsNoTracking(), filter);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.OccurredAt).ThenByDescending(e => e.Id)
            .Skip(Math.Max(0, page) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return new EventPage(items, total);
    }

    /// <summary>Users for the user filter (see <see cref="UserSearch"/>).</summary>
    public async Task<List<EventUser>> SearchUsersAsync(ClaimsPrincipal actor, string? term, CancellationToken ct = default)
    {
        if (UserSearch.NormalizeTerm(term) is not { } normalized || !await IsPermittedAsync(actor, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var users = await db.Users.AsNoTracking()
            .Matching(normalized)
            .OrderBy(u => u.UserName)
            .Take(UserSearch.MaxResults)
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName })
            .ToListAsync(ct);
        return users.Select(u => new EventUser(u.Id, u.UserName ?? "", UserSearch.FullName(u.FirstName, u.LastName))).ToList();
    }

    /// <summary>UTC time converted to the configured local time zone.</summary>
    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeZone);

    private IQueryable<EventLogEntry> Apply(IQueryable<EventLogEntry> query, EventFilter filter)
    {
        if (filter.From is { } from)
        {
            var start = ToUtc(from);
            query = query.Where(e => e.OccurredAt >= start);
        }

        if (filter.To is { } to)
        {
            var end = ToUtc(to.AddDays(1));
            query = query.Where(e => e.OccurredAt < end);
        }

        if (!string.IsNullOrEmpty(filter.UserId))
        {
            var userId = filter.UserId;
            query = query.Where(e => e.ActorUserId == userId || (e.SubjectType == SubjectTypes.User && e.SubjectId == userId));
        }

        if (filter.Categories is { Count: > 0 } categories)
        {
            var list = categories.ToList();
            query = query.Where(e => list.Contains(e.Category));
        }

        if (filter.MinimumLevel > EventLevel.Information)
        {
            var levels = Enum.GetValues<EventLevel>().Where(l => l >= filter.MinimumLevel).ToList();
            query = query.Where(e => levels.Contains(e.Level));
        }

        return query;
    }

    /// <summary>Start of the local day in UTC. If midnight is skipped by a DST change, the day starts one hour later.</summary>
    private DateTime ToUtc(DateOnly localDate)
    {
        var start = localDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        if (_timeZone.IsInvalidTime(start))
        {
            start = start.AddHours(1);
        }

        return TimeZoneInfo.ConvertTimeToUtc(start, _timeZone);
    }

    private async Task<bool> IsPermittedAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId
        && await permissionStore.HasPermissionAsync(userId, Permissions.ViewEventLog, ct);
}
