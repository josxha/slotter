using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Bookings;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.Email;

namespace Slotter.Announcements;

/// <summary>
/// Sends an announcement by email to the active accounts with an email address in its audience, rendered in the culture of the
/// acting request. The link goes to the home page, based on <see cref="AppOptions.PublicUrl"/>.
/// </summary>
public sealed class AnnouncementEmailSender(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    IEmailService email,
    EmailTemplateRenderer renderer,
    LocalClock clock,
    IOptionsMonitor<AppOptions> app,
    IOptionsMonitor<EmailOptions> emailOptions)
{
    /// <summary>Accounts that get <paramref name="announcement"/>, by user name.</summary>
    /// <param name="activeDays">Only accounts with last activity, a booking made for them or a completed event registration in this many days.</param>
    public async Task<List<ApplicationUser>> RecipientsAsync(Announcement announcement, int? activeDays, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var users = db.Users.AsNoTracking().Where(u => !u.IsDeactivated && u.Email != null && u.Email != "");
        if (announcement.Audience == AnnouncementAudience.Roles)
        {
            var roleIds = announcement.Roles.Select(r => r.RoleId).ToList();
            users = users.Where(u => db.UserRoles.Any(r => r.UserId == u.Id && roleIds.Contains(r.RoleId)));
        }

        if (activeDays is { } days)
        {
            var utcCutoff = clock.UtcNow.AddDays(-days);
            var now = clock.Now;
            var localCutoff = now.AddDays(-days);
            users = users.Where(u => u.LastActivityAt >= utcCutoff
                                     || db.Bookings.Any(b => b.UserId == u.Id && b.CreatedAt >= utcCutoff)
                                     || db.EventRegistrations.Any(r => r.UserId == u.Id && r.CompletedAt != null
                                                                       && db.Events.Any(e => e.Id == r.EventId && e.End >= localCutoff && e.End <= now)));
        }

        return await users.OrderBy(u => u.UserName).ToListAsync(ct);
    }

    /// <summary>Sends <paramref name="announcement"/> to its recipients; returns how many emails were sent.</summary>
    public async Task<int> SendAsync(Announcement announcement, int? activeDays, CancellationToken ct = default)
    {
        if (!emailOptions.CurrentValue.Enabled)
        {
            return 0;
        }

        var link = app.CurrentValue.Link("");
        var sent = 0;
        foreach (var user in await RecipientsAsync(announcement, activeDays, ct))
        {
            var to = EmailRecipient.For(user, user.Email!);
            var values = new Dictionary<string, string>
            {
                ["UserName"] = to.DisplayName ?? user.UserName ?? user.Email!,
                ["Title"] = announcement.Title,
                ["Text"] = announcement.Text,
            };
            if (await email.SendAsync(renderer.Render(to, EmailTypes.Announcement, values, link), ct))
            {
                sent++;
            }
        }

        return sent;
    }
}
