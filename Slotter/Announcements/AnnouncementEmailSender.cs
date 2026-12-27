using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Localization;
using Slotter.Bookings;
using Slotter.Components.Pages.Announcements;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.Email;
using Slotter.Localization;
using Slotter.Resources;

namespace Slotter.Announcements;

/// <summary>
/// Sends an announcement by email to the active accounts with a confirmed email address in its audience, each rendered in the
/// recipient's culture (<see cref="EmailCulture"/>), with the visibility period. The link goes to the home page, based on <see cref="AppOptions.PublicUrl"/>.
/// </summary>
public sealed class AnnouncementEmailSender(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    IEmailService email,
    EmailTemplateRenderer renderer,
    LocalClock clock,
    IOptionsMonitor<AppOptions> app,
    IOptionsMonitor<EmailOptions> emailOptions,
    IStringLocalizer<AppStrings> localizer)
{
    /// <summary>
    /// Sending stops after this many failures in a row: with the SMTP server down, each attempt waits for the timeout, and the save
    /// would wait for all recipients.
    /// </summary>
    public const int MaxFailuresInARow = 3;

    /// <summary>Whether email delivery is enabled; without it, "Send by email" is not offered.</summary>
    public bool Enabled => emailOptions.CurrentValue.Enabled;

    /// <summary>Accounts that get <paramref name="announcement"/>, by user name.</summary>
    /// <param name="activeDays">Only accounts with last activity, a booking made for them or a completed event registration in this many days.</param>
    public async Task<List<ApplicationUser>> RecipientsAsync(Announcement announcement, int? activeDays, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var users = db.Users.AsNoTracking().Where(u => !u.IsDeactivated && u.EmailConfirmed && u.Email != null && u.Email != "");
        if (announcement.Audience == AnnouncementAudience.Roles)
        {
            var roleIds = announcement.Roles.Select(r => r.RoleId).ToList();
            users = users.HoldingAnyOf(db, roleIds);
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

    /// <summary>
    /// Sends <paramref name="announcement"/> to its recipients; returns how many emails were sent, or null if email delivery is
    /// disabled. Stops after <see cref="MaxFailuresInARow"/> failed sends in a row.
    /// </summary>
    public async Task<int?> SendAsync(Announcement announcement, int? activeDays, CancellationToken ct = default)
    {
        if (!Enabled)
        {
            return null;
        }

        var link = app.CurrentValue.Link("");
        var sent = 0;
        var failures = 0;
        foreach (var user in await RecipientsAsync(announcement, activeDays, ct))
        {
            EmailMessage message;
            using (CultureScope.Use(EmailCulture.For(user)))
            {
                var to = EmailRecipient.For(user, user.Email!);
                var values = new Dictionary<string, string>
                {
                    ["RecipientName"] = to.DisplayName ?? user.UserName ?? user.Email!,
                    ["Title"] = announcement.LocalName(),
                    ["Text"] = announcement.LocalDescription()!,
                    ["Visible"] = AnnouncementText.Visible(announcement, localizer),
                };
                message = renderer.Render(to, EmailTypes.Announcement, values, link);
            }

            if (await email.SendAsync(message, ct))
            {
                sent++;
                failures = 0;
            }
            else if (++failures >= MaxFailuresInARow)
            {
                break;
            }
        }

        return sent;
    }
}
