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
using Slotter.Payments;
using Slotter.Resources;

namespace Slotter.Events;

/// <summary>
/// Registration and waiting-list emails, rendered in the recipient's culture (<see cref="EmailCulture"/>): emails to the participant fall
/// back to <see cref="EventRegistration.Culture"/>, notices to the responsible user to the culture of the request. Links go to the event
/// page, based on <see cref="AppOptions.PublicUrl"/>. Failures are recorded by the email
/// service and ignored; nothing is rendered while email is disabled.
/// </summary>
public sealed class RegistrationEmailSender(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    IEmailService email,
    EmailTemplateRenderer renderer,
    IStringLocalizer<AppStrings> localizer,
    IOptionsMonitor<AppOptions> app,
    IOptionsMonitor<EmailOptions> emailOptions,
    LocalClock clock)
{
    /// <summary>Confirmation to the participant and notice to the responsible user.</summary>
    public async Task SendRegisteredAsync(Event ev, EventRegistration registration, CancellationToken ct = default)
    {
        await SendToParticipantAsync(EmailTypes.EventRegistered, ev, registration, null, ct);
        await SendNoticeAsync(EmailTypes.EventRegistrationNotice, ev, registration, ct);
    }

    /// <summary>Notice to the responsible user that a participant cancelled their own registration.</summary>
    public Task SendOwnCancellationAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendNoticeAsync(EmailTypes.EventRegistrationCancelledNotice, ev, registration, ct);

    /// <summary>To a participant removed by a manager, with the reason if given.</summary>
    public Task SendRemovedAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendToParticipantAsync(EmailTypes.EventRegistrationRemoved, ev, registration,
            () => registration.CancellationReason is { } reason ? [$"{localizer["Event_Field_CancellationReason"]}: {reason}"] : [], ct);

    /// <summary>To each participant and waiting user of a cancelled event, with the reason.</summary>
    public async Task SendCancelledAsync(Event ev, IEnumerable<EventRegistration> registrations, string? reason, CancellationToken ct = default)
    {
        foreach (var registration in registrations)
        {
            // Evaluated per recipient in their language; an automatic cancellation has no stored reason.
            string Reason() => EventFormat.CancellationReason(reason, ev.CancelledAutomatically, localizer) ?? "";
            if (registration.Status == EventRegistrationStatus.WaitingEnded)
            {
                await SendToParticipantAsync(EmailTypes.WaitingListEnded, ev, registration,
                    () => [$"{localizer["Event_Field_CancellationReason"]}: {Reason()}"], ct);
                continue;
            }

            await SendToParticipantAsync(EmailTypes.EventRegistrationEventCancelled, ev, registration,
                () => [$"{localizer["Event_Field_CancellationReason"]}: {Reason()}"], ct);
        }
    }

    /// <summary>Confirmation of joining the waiting list.</summary>
    public Task<bool> SendWaitingListJoinedAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendToParticipantAsync(EmailTypes.WaitingListJoined, ev, registration, null, ct);

    /// <summary>To a user on the waiting list: a place became free; they register on the event page.</summary>
    public Task<bool> SendPlaceFreeAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendToParticipantAsync(EmailTypes.WaitingListPlaceFree, ev, registration, null, ct);

    /// <summary>
    /// To a user whose waiting-list entry ended: with <paramref name="reason"/> (event cancelled) or because
    /// registration closed.
    /// </summary>
    public Task<bool> SendWaitingListEndedAsync(Event ev, EventRegistration registration, string? reason, CancellationToken ct = default) =>
        SendToParticipantAsync(EmailTypes.WaitingListEnded, ev, registration,
            () => [$"{localizer["Event_Field_CancellationReason"]}: {reason ?? localizer["WaitingList_Closed"].Value}"], ct);

    /// <summary>To a user removed from the waiting list by a manager, with the reason if given.</summary>
    public Task SendWaitingListRemovedAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendToParticipantAsync(EmailTypes.WaitingListRemoved, ev, registration,
            () => registration.CancellationReason is { } reason ? [$"{localizer["Event_Field_CancellationReason"]}: {reason}"] : [], ct);

    /// <summary>To a participant whose registration awaiting payment became confirmed.</summary>
    public Task<bool> SendConfirmedAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendToParticipantAsync(EmailTypes.EventRegistrationConfirmed, ev, registration, null, ct);

    /// <summary>To a participant whose registration was cancelled because it was not paid in time.</summary>
    public Task<bool> SendPaymentExpiredAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendToParticipantAsync(EmailTypes.EventRegistrationPaymentExpired, ev, registration,
            () => [$"{localizer["Event_Field_CancellationReason"]}: {localizer["Payment_NotPaidInTime"].Value}"], ct);

    /// <summary>Reminder to the participant.</summary>
    public Task<bool> SendReminderAsync(Event ev, EventRegistration registration, CancellationToken ct = default) =>
        SendToParticipantAsync(EmailTypes.EventReminder, ev, registration, null, ct);

    /// <param name="extra">Built after switching to the recipient's culture, so its texts are localized in it.</param>
    private async Task<bool> SendToParticipantAsync(string type, Event ev, EventRegistration registration, Func<IReadOnlyList<string>>? extra,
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

        using var culture = CultureScope.Use(EmailCulture.For(recipient, registration.Culture));
        var lines = EventLines(ev);
        if (type is EmailTypes.EventRegistered or EmailTypes.EventReminder)
        {
            if (registration.Fee is { } fee && fee > 0)
            {
                lines.Add($"{localizer["Event_Field_Fee"]}: {CurrencyFormat.Format(fee, app.CurrentValue.Currency)}");
            }

            if (type is EmailTypes.EventRegistered && registration.IsAwaitingPayment)
            {
                var open = (await PaymentLedger.StateAsync(db, PaymentSubject.Registration(registration.Id), registration.Fee ?? 0m, ct)).Open;
                lines.Add(localizer["Payment_AwaitingUntil", BookingFormat.DayTime(clock.ToLocal(registration.PaymentDueAt!.Value)),
                    CurrencyFormat.Format(open, app.CurrentValue.Currency)]);
            }

            lines.AddRange(registration.Answers.Select(a => $"{a.Label}: {EventAnswerFormat.Text(a, localizer)}"));
            if (type is EmailTypes.EventRegistered && !string.IsNullOrWhiteSpace(ev.LocalDescription()))
            {
                lines.Add($"{localizer["Event_Field_Description"]}:\n{ev.LocalDescription()}");
            }
        }

        lines.AddRange(extra?.Invoke() ?? []);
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
        using var culture = CultureScope.Use(EmailCulture.For(recipient));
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
            ["EventName"] = ev.LocalName(),
            ["Interval"] = BlockedTimeFormat.Period(ev.Start, ev.End, localizer),
            ["Details"] = string.Join("\n", lines),
        };
        var message = renderer.Render(to, type, values, app.CurrentValue.Link($"events/{ev.Id.ToString(CultureInfo.InvariantCulture)}"));
        return await email.SendAsync(message, ct);
    }

    private List<string> EventLines(Event ev) =>
    [
        $"{localizer["Event_Field_Name"]}: {ev.LocalName()}",
        $"{localizer["Event_Field_Period"]}: {BlockedTimeFormat.Period(ev.Start, ev.End, localizer)}",
    ];
}
