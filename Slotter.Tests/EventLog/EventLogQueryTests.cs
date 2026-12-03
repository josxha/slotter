using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.EventLog;

public sealed class EventLogQueryTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;
    private readonly EventLogQueryService _query;
    private ApplicationUser _admin = null!;

    public EventLogQueryTests()
    {
        _scope = _f.Services.CreateScope();
        _query = _scope.ServiceProvider.GetRequiredService<EventLogQueryService>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _f.Dispose();
    }

    private ClaimsPrincipal Admin => AccessControlFixture.Principal(_admin);

    private async Task InitAsync()
    {
        _admin = await _f.CreateUserAsync("admin");
        await ClearAsync();
    }

    private async Task ClearAsync()
    {
        using var scope = _f.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().EventLogEntries.ExecuteDeleteAsync();
    }

    /// <summary>Stores an event at the given UTC time.</summary>
    private async Task AddAsync(DateTime utc, string type, EventLevel level = EventLevel.Information, EventCategory category = EventCategory.Roles,
        string? actorId = null, string? subjectUserId = null)
    {
        using var scope = _f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.EventLogEntries.Add(new EventLogEntry
        {
            OccurredAt = utc, Type = type, Level = level, Category = category, ActorUserId = actorId, ActorName = actorId,
            SubjectType = subjectUserId is null ? null : SubjectTypes.User, SubjectId = subjectUserId, SubjectName = subjectUserId,
        });
        await db.SaveChangesAsync();
    }

    private async Task<List<string>> TypesAsync(EventFilter filter) =>
        (await _query.SearchAsync(Admin, filter, 0)).Items.Select(e => e.Type).ToList();

    private static readonly DateTime Noon = new(2026, 12, 1, 11, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Newest_first_with_paging()
    {
        await InitAsync();
        for (var i = 0; i < 120; i++)
        {
            await AddAsync(Noon.AddMinutes(i), $"E{i}");
        }

        var first = await _query.SearchAsync(Admin, new EventFilter(), 0);
        var last = await _query.SearchAsync(Admin, new EventFilter(), 2);
        Assert.Equal((120, 50, "E119"), (first.TotalCount, first.Items.Count, first.Items[0].Type));
        Assert.Equal((20, "E19", "E0"), (last.Items.Count, last.Items[0].Type, last.Items[^1].Type));
    }

    [Fact]
    public async Task User_filter_matches_actor_and_affected_user()
    {
        await InitAsync();
        await AddAsync(Noon, "AnnaAddedBen", actorId: "anna", subjectUserId: "ben");
        await AddAsync(Noon.AddMinutes(1), "BenSignedIn", actorId: "ben", subjectUserId: "ben");
        await AddAsync(Noon.AddMinutes(2), "Other", actorId: "anna");

        Assert.Equal(["BenSignedIn", "AnnaAddedBen"], await TypesAsync(new EventFilter(UserId: "ben")));
    }

    [Fact]
    public async Task Date_range_is_inclusive_in_local_time()
    {
        await InitAsync();
        // Europe/Berlin is UTC+1 in December: local day 1 Dec = 30 Nov 23:00 UTC to 1 Dec 23:00 UTC.
        await AddAsync(new DateTime(2026, 11, 30, 22, 59, 0, DateTimeKind.Utc), "Before");
        await AddAsync(new DateTime(2026, 11, 30, 23, 0, 0, DateTimeKind.Utc), "Start");
        await AddAsync(new DateTime(2026, 12, 2, 22, 59, 0, DateTimeKind.Utc), "End");
        await AddAsync(new DateTime(2026, 12, 2, 23, 0, 0, DateTimeKind.Utc), "After");

        Assert.Equal(["End", "Start"], await TypesAsync(new EventFilter(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2))));
    }

    [Fact]
    public async Task Level_and_category_filters_combine()
    {
        await InitAsync();
        await AddAsync(Noon, "Info");
        await AddAsync(Noon, "Warn", EventLevel.Warning);
        await AddAsync(Noon, "Err", EventLevel.Error);
        await AddAsync(Noon, "AuthWarn", EventLevel.Warning, EventCategory.Authentication);

        Assert.Equal(["Err", "Warn"], (await TypesAsync(new EventFilter(Categories: [EventCategory.Roles], MinimumLevel: EventLevel.Warning))).Order());
        Assert.Equal(["AuthWarn", "Err", "Warn"], (await TypesAsync(new EventFilter(MinimumLevel: EventLevel.Warning))).Order());
    }

    [Fact]
    public async Task Search_requires_view_event_log()
    {
        await InitAsync();
        await AddAsync(Noon, "E");
        var other = AccessControlFixture.Principal(await _f.CreateUserAsync("jdoe"));
        Assert.Equal(0, (await _query.SearchAsync(other, new EventFilter(), 0)).TotalCount);
        Assert.Empty(await _query.SearchUsersAsync(other, "admin"));
    }

    [Fact]
    public async Task Role_with_view_event_log_grants_access()
    {
        await InitAsync();
        var jdoe = await _f.CreateUserAsync("jdoe", "Jane", "Doe");
        var roles = _f.Roles(_scope);
        var role = (await roles.SaveAsync(Admin, null, "Auditors", [Permissions.ViewEventLog])).Id!;
        await roles.AddMemberAsync(Admin, role, jdoe.Id);
        _f.Time.Advance(PermissionCache.Lifetime);

        Assert.True((await _query.SearchAsync(AccessControlFixture.Principal(jdoe), new EventFilter(), 0)).TotalCount > 0);
        Assert.Equal(["jdoe"], (await _query.SearchUsersAsync(AccessControlFixture.Principal(jdoe), "jane d")).Select(u => u.UserName));
    }
}
