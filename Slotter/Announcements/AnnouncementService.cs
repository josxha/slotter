using Slotter.Localization;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Announcements;

public sealed record AnnouncementResult(IReadOnlyList<AnnouncementIssue> Errors, int? Id = null)
{
    public bool Succeeded => Errors.Count == 0;

    public static AnnouncementResult Fail(AnnouncementIssueCode code, string field = AnnouncementFields.General) => new([new(code, field)]);
}

/// <summary>"Send by email" for a new announcement.</summary>
/// <param name="ActiveDays">Only accounts active in this many days (1–<see cref="AnnouncementRules.MaxActiveDays"/>); null = all.</param>
public sealed record AnnouncementEmail(int? ActiveDays = null);

/// <summary>An announcement as the home page shows it.</summary>
public sealed record ShownAnnouncement(int Id, string Title, string Text, DateOnly Since, bool Pinned, bool IsNew);

/// <summary>A role to choose as audience.</summary>
public sealed record AnnouncementRoleChoice(string Id, string Name);

/// <summary>
/// Manages announcements and selects those shown to a viewer. Management requires <see cref="Permissions.ManageAnnouncements"/>;
/// changes are recorded in the event log.
/// </summary>
public sealed class AnnouncementService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events,
    AnnouncementEmailSender emails,
    IOptions<Configuration.AppOptions> app)
{
    /// <summary>Announcements that apply to <paramref name="viewer"/> today, in display order. Visitors who are not signed in see audience "Everyone".</summary>
    public async Task<List<ShownAnnouncement>> GetShownAsync(ClaimsPrincipal viewer, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.Now);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        IReadOnlySet<string>? roleIds = null;
        if (viewer.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId)
        {
            roleIds = await permissions.RoleIdsOfAsync(userId, ct);
        }

        // Few rows: visibility and audience are decided by AnnouncementRules only; visitors load just audience "Everyone".
        var candidates = await db.Announcements.AsNoTracking().Include(a => a.Roles)
            .Where(a => roleIds != null || a.Audience == AnnouncementAudience.Everyone)
            .ToListAsync(ct);
        return AnnouncementRules.Order(candidates.Where(a => AnnouncementRules.IsVisible(a, today) && AnnouncementRules.AppliesTo(a, roleIds)))
            .Select(a => new ShownAnnouncement(a.Id, a.LocalName(), a.LocalDescription()!, AnnouncementRules.Since(a), a.Pinned, AnnouncementRules.IsNew(a, today)))
            .ToList();
    }

    /// <summary>All announcements in display order, for the management list.</summary>
    public async Task<List<Announcement>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return AnnouncementRules.Order(await db.Announcements.AsNoTracking().Include(a => a.Roles).ToListAsync(ct)).ToList();
    }

    public async Task<Announcement?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Announcements.AsNoTracking().Include(a => a.Roles).FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    /// <summary>Roles to choose as audience, by name; roles holding all permissions are left out.</summary>
    public async Task<List<AnnouncementRoleChoice>> GetRoleChoicesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roles = await db.Roles.AsNoTracking().Select(r => new AnnouncementRoleChoice(r.Id, r.Name ?? r.Id)).ToListAsync(ct);
        return roles.Where(r => !BuiltInRoles.HoldsAllPermissions(r.Id)).OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// Creates (<see cref="Announcement.Id"/> = 0) or updates an announcement. A new announcement with <paramref name="email"/> is then
    /// sent once to its audience; <paramref name="email"/> is ignored when editing.
    /// </summary>
    public async Task<AnnouncementResult> SaveAsync(ClaimsPrincipal actor, Announcement input, AnnouncementEmail? email = null,
        CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return AnnouncementResult.Fail(AnnouncementIssueCode.NotAllowed);
        }

        var issues = AnnouncementRules.NormalizeAndValidate(input);
        issues.AddRange(AnnouncementRules.NormalizeTranslations(input, app.Value.ContentLanguage));
        if (input.Id != 0)
        {
            email = null;
        }

        if (email is not null)
        {
            issues.AddRange(AnnouncementRules.ValidateEmail(email));
        }

        if (issues.Count > 0)
        {
            return new AnnouncementResult(issues);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var roleIds = input.Roles.Select(r => r.RoleId).ToList();
        if (await db.Roles.CountAsync(r => roleIds.Contains(r.Id), ct) != roleIds.Count)
        {
            // A chosen role was deleted meanwhile.
            return AnnouncementResult.Fail(AnnouncementIssueCode.RolesRequired, AnnouncementFields.Roles);
        }

        Announcement entity;
        if (input.Id == 0)
        {
            entity = new Announcement { CreatedAt = clock.Now };
            db.Announcements.Add(entity);
        }
        else
        {
            if (await db.Announcements.Include(a => a.Roles).FirstOrDefaultAsync(a => a.Id == input.Id, ct) is not { } existing)
            {
                return AnnouncementResult.Fail(AnnouncementIssueCode.NotFound);
            }

            entity = existing;
        }

        entity.Title = input.Title;
        entity.Text = input.Text;
        entity.Translations = input.Translations;
        entity.VisibleFrom = input.VisibleFrom;
        entity.VisibleUntil = input.VisibleUntil;
        entity.Pinned = input.Pinned;
        entity.Audience = input.Audience;
        entity.Roles.RemoveAll(r => !roleIds.Contains(r.RoleId));
        entity.Roles.AddRange(roleIds.Where(id => entity.Roles.All(r => r.RoleId != id)).Select(id => new AnnouncementRole { RoleId = id }));
        await db.SaveChangesAsync(ct);

        await RecordAsync(actor, input.Id == 0 ? EventTypes.Announcements.Created : EventTypes.Announcements.Changed, entity);
        if (email is not null)
        {
            // Sent after the save: a failed send is recorded by the email service and does not undo the announcement.
            // With email delivery disabled nothing is attempted and nothing is stored.
            if (await emails.SendAsync(entity, email.ActiveDays, ct) is { } sent)
            {
                entity.EmailSentAt = clock.UtcNow;
                entity.EmailRecipients = sent;
                await db.SaveChangesAsync(ct);
                await RecordAsync(actor, EventTypes.Announcements.Sent, entity,
                    new Dictionary<string, string> { [EventDetailKeys.Count] = sent.ToString(CultureInfo.InvariantCulture) });
            }
        }

        return new AnnouncementResult([], entity.Id);
    }

    public async Task<AnnouncementResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return AnnouncementResult.Fail(AnnouncementIssueCode.NotAllowed);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct) is not { } announcement)
        {
            return AnnouncementResult.Fail(AnnouncementIssueCode.NotFound);
        }

        db.Announcements.Remove(announcement);
        await db.SaveChangesAsync(ct);
        await RecordAsync(actor, EventTypes.Announcements.Deleted, announcement);
        return new AnnouncementResult([]);
    }

    private async Task<bool> MayManageAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId
        && await permissions.HasPermissionAsync(userId, Permissions.ManageAnnouncements, ct);

    private Task RecordAsync(ClaimsPrincipal actor, string type, Announcement announcement, IReadOnlyDictionary<string, string>? details = null) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Announcements, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.Announcement, announcement.Id.ToString(CultureInfo.InvariantCulture), announcement.Title), details));
}
