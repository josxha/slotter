using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.Email;
using Slotter.Localization;
using Slotter.Resources;

namespace Slotter.Events;

/// <summary>
/// Emails to the responsible user of an event when another user assigns or cancels it, or the system cancels it. Rendered in the recipient's culture (<see cref="EmailCulture"/>);
/// the link goes to the event, or to the bookings page for recipients without "manage events", based on <see cref="AppOptions.PublicUrl"/>. Returns false if nothing was sent.
/// </summary>
public sealed class EventEmailSender(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    IEmailService email,
    EmailTemplateRenderer renderer,
    IStringLocalizer<AppStrings> localizer,
    IOptionsMonitor<AppOptions> app,
    IOptionsMonitor<EmailOptions> emailOptions)
{
    /// <param name="type"><see cref="EmailTypes.EventAssigned"/> or <see cref="EmailTypes.EventCancelled"/>.</param>
    /// <param name="ev">With resources loaded.</param>
    public async Task<bool> SendAsync(string type, Event ev, string recipientId, string? actorId, CancellationToken ct = default)
    {
        if (!emailOptions.CurrentValue.Enabled)
        {
            return false;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var recipient = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == recipientId, ct);
        if (recipient is null || string.IsNullOrWhiteSpace(recipient.Email))
        {
            return false;
        }

        var actor = actorId is null ? null : await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == actorId, ct);
        using var culture = CultureScope.Use(EmailCulture.For(recipient));
        var to = EmailRecipient.For(recipient, recipient.Email);
        var period = BlockedTimeFormat.Period(ev.Start, ev.End, localizer);
        var lines = new List<string>
        {
            $"{localizer["Event_Field_Name"]}: {ev.LocalName()}",
            $"{localizer["Event_Field_Period"]}: {period}",
        };
        if (ev.Resources.Count > 0)
        {
            lines.Add($"{localizer["Event_Field_Resources"]}: {string.Join(", ", ev.Resources.Select(r => r.Resource!.LocalName()).Distinct().Order(StringComparer.CurrentCultureIgnoreCase))}");
        }

        if (actor is not null)
        {
            var name = EmailRecipient.For(actor, actor.Email ?? "").DisplayName ?? actor.UserName ?? actor.Id;
            lines.Add($"{localizer[$"Email_{type}_ActedBy"]}: {name}");
        }

        else if (type == EmailTypes.EventCancelled && ev.CancelledAutomatically)
        {
            lines.Add(localizer["Email_EventCancelled_Automatically"]);
        }

        if (type == EmailTypes.EventCancelled && EventFormat.CancellationReason(ev.CancellationReason, ev.CancelledAutomatically, localizer) is { } reason)
        {
            lines.Add($"{localizer["Event_Field_CancellationReason"]}: {reason}");
        }

        var values = new Dictionary<string, string>
        {
            ["RecipientName"] = to.DisplayName ?? recipient.UserName ?? recipient.Email,
            ["EventName"] = ev.LocalName(),
            ["Interval"] = period,
            ["Details"] = string.Join("\n", lines),
        };
        // Without "manage events" the event page is denied; the event's bookings are visible on the bookings page.
        var path = await permissions.HasPermissionAsync(recipientId, Permissions.ManageEvents, ct)
            ? $"events/{ev.Id.ToString(CultureInfo.InvariantCulture)}"
            : "bookings";
        var message = renderer.Render(to, type, values, app.CurrentValue.Link(path));
        return await email.SendAsync(message, ct);
    }
}
