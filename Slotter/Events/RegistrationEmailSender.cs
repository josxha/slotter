using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Slotter.BlockedTimes;
using Slotter.Bookings;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.Email;
using Slotter.Localization;
using Slotter.Resources;

namespace Slotter.Events;

/// <summary>
/// Registration and waiting-list emails. Confirmation, reminder and the waiting-list emails sent without a request of the user (joined,
/// promoted, ended) are rendered in <see cref="EventRegistration.Culture"/>, the others in the culture of the acting request. Links go to the event page, based on <see cref="AppOptions.PublicUrl"/>. Failures are recorded by the email
/// service and ignored; nothing is rendered while email is disabled.
/// </summary>
public sealed class RegistrationEmailSender(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    IEmailService email,
    EmailTemplateRenderer renderer,
    IStringLocalizer<AppStrings> localizer,
    IOptionsMonitor<AppOptions> app,
    IOptionsMonitor<EmailOptions> emailOptions)
{
    /// <summary>Confirmation to the participant and notice to the responsible user.</summary>
    public async Task SendRegisteredAsync(Event ev, EventRegistration registration, CancellationToken ct = default)
    {
        await SendInCultureAsync(EmailTypes.EventRegistered, ev, registration, null, ct);
        await SendNoticeAsync(EmailTypes.EventRegistrationNotice, ev, registration, ct);
    }

    /// <summary>Notice to the responsible user that a participant cancelled their own registration.</summary>
    public Task SendOwnCancellationAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendNoticeAsync(EmailTypes.EventRegistrationCancelledNotice, ev, registration, ct);

    /// <summary>To a participant removed by a manager, with the reason if given.</summary>
    public Task SendRemovedAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendToParticipantAsync(EmailTypes.EventRegistrationRemoved, ev, registration,
            registration.CancellationReason is { } reason ? [$"{localizer["Event_Field_CancellationReason"]}: {reason}"] : [], ct);

    /// <summary>To each participant and waiting user of a cancelled event, with the reason.</summary>
    public async Task SendCancelledAsync(Event ev, IEnumerable<EventRegistration> registrations, string reason, CancellationToken ct = default)
    {
        foreach (var registration in registrations)
        {
            if (registration.Status == EventRegistrationStatus.WaitingEnded)
            {
                await SendWaitingListEndedAsync(ev, registration, reason, ct);
                continue;
            }

            await SendToParticipantAsync(EmailTypes.EventRegistrationEventCancelled, ev, registration,
                [$"{localizer["Event_Field_CancellationReason"]}: {reason}"], ct);
        }
    }

    /// <summary>Confirmation of joining the waiting list, with the position, in the entry's culture.</summary>
    public Task<bool> SendWaitingListJoinedAsync(Event ev, EventRegistration registration, int position, CancellationToken ct = default) =>
        SendInCultureAsync(EmailTypes.WaitingListJoined, ev, registration,
            () => [$"{localizer["WaitingList_Field_Position"]}: {position.ToString(CultureInfo.CurrentCulture)}"], ct);

    /// <summary>Confirmation of a promotion in the entry's culture, and the registration notice to the responsible user.</summary>
    public async Task SendPromotedAsync(Event ev, EventRegistration registration, CancellationToken ct = default)
    {
        await SendInCultureAsync(EmailTypes.WaitingListPromoted, ev, registration, null, ct);
        await SendNoticeAsync(EmailTypes.EventRegistrationNotice, ev, registration, ct);
    }

    /// <summary>
    /// To a user whose waiting-list entry ended, in the entry's culture: with <paramref name="reason"/> (event cancelled) or because
    /// registration closed.
    /// </summary>
    public Task<bool> SendWaitingListEndedAsync(Event ev, EventRegistration registration, string? reason, CancellationToken ct = default) =>
        SendInCultureAsync(EmailTypes.WaitingListEnded, ev, registration,
            () => [$"{localizer["Event_Field_CancellationReason"]}: {reason ?? localizer["WaitingList_Closed"].Value}"], ct);

    /// <summary>To a user removed from the waiting list by a manager, with the reason if given.</summary>
    public Task SendWaitingListRemovedAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendToParticipantAsync(EmailTypes.WaitingListRemoved, ev, registration,
            registration.CancellationReason is { } reason ? [$"{localizer["Event_Field_CancellationReason"]}: {reason}"] : [], ct);

    /// <summary>To each participant of a moved event, with the old period.</summary>
    public async Task SendMovedAsync(Event ev, IEnumerable<EventRegistration> registrations, DateTime oldStart, DateTime oldEnd,
        CancellationToken ct = default)
    {
        foreach (var registration in registrations)
        {
            await SendToParticipantAsync(EmailTypes.EventMoved, ev, registration,
                [$"{localizer["Registration_Field_OldPeriod"]}: {BlockedTimeFormat.Period(oldStart, oldEnd, localizer)}"], ct);
        }
    }

    /// <summary>Reminder to the participant in the registration's culture.</summary>
    public Task<bool> SendReminderAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendInCultureAsync(EmailTypes.EventReminder, ev, registration, null, ct);

    /// <param name="extra">Built after switching to the entry's culture, so its texts are localized in it.</param>
    private async Task<bool> SendInCultureAsync(string type, Event ev, EventRegistration registration, Func<IReadOnlyList<string>>? extra,
        CancellationToken ct)
    {
        var (culture, uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureOf(registration);
            return await SendToParticipantAsync(type, ev, registration, extra?.Invoke() ?? [], ct);
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }
    }

    private async Task<bool> SendToParticipantAsync(string type, Event ev, EventRegistration registration, IReadOnlyList<string> extra,
        CancellationToken ct)
    {
        if (!emailOptions.CurrentValue.Enabled)
        {
            return false;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var recipient = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == registration.UserId, ct);
        if (recipient is null || string.IsNullOrWhiteSpace(recipient.Email))
        {
            return false;
        }

        var lines = EventLines(ev);
        if (type is EmailTypes.EventRegistered or EmailTypes.EventReminder or EmailTypes.WaitingListPromoted)
        {
            if (registration.Fee is { } fee && fee > 0)
            {
                lines.Add($"{localizer["Event_Field_Fee"]}: {CurrencyFormat.Format(fee, app.CurrentValue.Currency)}");
            }

            lines.AddRange(registration.Answers.Select(a => $"{a.Label}: {EventAnswerFormat.Text(a, localizer)}"));
            if (type is EmailTypes.EventRegistered or EmailTypes.WaitingListPromoted && !string.IsNullOrWhiteSpace(ev.Description))
            {
                lines.Add($"{localizer["Event_Field_Description"]}:\n{ev.Description}");
            }
        }

        lines.AddRange(extra);
        return await SendAsync(type, ev, recipient, lines, ct);
    }

    private async Task<bool> SendNoticeAsync(string type, Event ev, EventRegistration registration, CancellationToken ct)
    {
        if (!emailOptions.CurrentValue.Enabled || ev.ResponsibleUserId is not { } responsibleId || responsibleId == registration.UserId)
        {
            return false;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var recipient = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == responsibleId, ct);
        var participant = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == registration.UserId, ct);
        if (recipient is null || string.IsNullOrWhiteSpace(recipient.Email) || participant is null)
        {
            return false;
        }

        var active = await db.EventRegistrations.CountAsync(r => r.EventId == ev.Id && r.Status == EventRegistrationStatus.Registered, ct);
        var lines = EventLines(ev);
        lines.Add($"{localizer["Registration_Field_Participant"]}: {EmailRecipient.For(participant, participant.Email ?? "").DisplayName ?? participant.UserName}");
        lines.Add(ev.Places is { } places
            ? $"{localizer["Registration_Field_FreePlaces"]}: {EventRegistrationRules.FreePlaces(places, active)!.Value.ToString(CultureInfo.CurrentCulture)}"
            : $"{localizer["Event_Field_Registered"]}: {active.ToString(CultureInfo.CurrentCulture)}");
        return await SendAsync(type, ev, recipient, lines, ct);
    }

    private async Task<bool> SendAsync(string type, Event ev, ApplicationUser recipient, List<string> lines, CancellationToken ct)
    {
        var to = EmailRecipient.For(recipient, recipient.Email!);
        var values = new Dictionary<string, string>
        {
            ["RecipientName"] = to.DisplayName ?? recipient.UserName ?? recipient.Email!,
            ["EventName"] = ev.Name,
            ["Interval"] = BlockedTimeFormat.Period(ev.Start, ev.End, localizer),
            ["Details"] = string.Join("\n", lines),
        };
        var message = renderer.Render(to, type, values, app.CurrentValue.Link($"events/{ev.Id.ToString(CultureInfo.InvariantCulture)}"));
        return await email.SendAsync(message, ct);
    }

    private List<string> EventLines(Event ev) =>
    [
        $"{localizer["Event_Field_Name"]}: {ev.Name}",
        $"{localizer["Event_Field_Period"]}: {BlockedTimeFormat.Period(ev.Start, ev.End, localizer)}",
    ];

    private static CultureInfo CultureOf(EventRegistration registration) =>
        LocalizationExtensions.SupportedCultures.Contains(registration.Culture)
            ? CultureInfo.GetCultureInfo(registration.Culture)
            : CultureInfo.GetCultureInfo(LocalizationExtensions.DefaultCulture);
}
