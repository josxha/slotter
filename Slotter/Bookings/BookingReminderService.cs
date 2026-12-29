using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Data;
using Slotter.Email;
using Slotter.Localization;

namespace Slotter.Bookings;

/// <summary>
/// Sends due booking reminders every minute. A reminder is due when the lead time before the start is reached, the booking
/// was scheduled before that moment, and no reminder was sent for the current start. Polling for "not yet sent" also sends
/// reminders that fell into a downtime. Sends no reminders while <see cref="BookingsOptions.ReminderLeadMinutes"/> is 0; the value is read
/// on every tick. Also sends the "loan overdue" email once per lent loan past its end, independent of the lead time. Like reminders, a notice
/// is claimed also while email is disabled and not sent later.
/// </summary>
public sealed class BookingReminderService(
    IServiceScopeFactory scopeFactory,
    IOptionsMonitor<BookingsOptions> options,
    IOptionsMonitor<EmailOptions> emailOptions,
    TimeProvider time,
    ILogger<BookingReminderService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Emails to recipients without a preferred or stored culture have no request culture here; use the app's default instead of the server's.
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(LocalizationExtensions.DefaultCulture);
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try
            {
                await SendDueAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Sending booking reminders failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>
    /// Handles every due reminder: claims it by setting <see cref="Booking.ReminderSentAt"/>, then sends. The claim only succeeds if
    /// the booking is unchanged since it was loaded and not cancelled, so a change or cancellation during a slow send of another
    /// reminder is not overwritten. A claimed reminder counts as sent also when the send failed (recorded by the email service) or
    /// email is disabled. Returns the number of handled bookings.
    /// </summary>
    public async Task<int> SendDueAsync(CancellationToken ct = default)
    {
        var lead = options.CurrentValue.ReminderLeadMinutes;
        await using var scope = scopeFactory.CreateAsyncScope();
        var overdue = await SendOverdueAsync(scope.ServiceProvider, ct);
        if (lead == 0)
        {
            return overdue;
        }

        var clock = scope.ServiceProvider.GetRequiredService<LocalClock>();
        var sender = scope.ServiceProvider.GetRequiredService<BookingEmailSender>();
        var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var now = clock.Now;
        var horizon = now.AddMinutes(lead);
        var candidates = await db.Bookings.AsNoTracking()
            .Include(b => b.Values)
            .Include(b => b.Attributes).Include(b => b.FieldValues)
            .AsSplitQuery()
            .Where(b => b.SendReminder && b.CancelledAt == null && b.ReminderSentAt == null && b.UserId != null
                        && b.Start > now && b.Start <= horizon)
            .ToListAsync(ct);
        var due = candidates.Where(b => b.ScheduledAt < b.Start.AddMinutes(-lead)).OrderBy(b => b.Start).ToList();
        var handled = 0;
        foreach (var booking in due)
        {
            var sentAt = clock.UtcNow;
            var claimed = await db.Bookings
                .Where(b => b.Id == booking.Id && b.ReminderSentAt == null && b.CancelledAt == null && b.SendReminder
                            && b.Start == booking.Start && b.ChangedAt == booking.ChangedAt)
                .ExecuteUpdateAsync(u => u.SetProperty(b => b.ReminderSentAt, sentAt), ct);
            if (claimed == 0)
            {
                continue;
            }

            handled++;
            if (emailOptions.CurrentValue.Enabled
                && await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == booking.UserId, ct) is { } user)
            {
                await sender.SendAsync(EmailTypes.BookingReminder, booking, user, actedBy: null, ct: ct);
            }
        }

        return overdue + handled + await SendDueRegistrationsAsync(scope.ServiceProvider, db, clock, lead, ct);
    }

    /// <summary>
    /// Sends "loan overdue" once for each lent loan whose end has passed and that is not returned (spec lending, "Overdue email"); claimed by
    /// setting <see cref="Booking.OverdueNoticeSentAt"/> like reminders. Independent of the reminder lead time.
    /// </summary>
    private async Task<int> SendOverdueAsync(IServiceProvider services, CancellationToken ct)
    {
        var clock = services.GetRequiredService<LocalClock>();
        var sender = services.GetRequiredService<BookingEmailSender>();
        var resources = services.GetRequiredService<Bookables.ResourceService>();
        var dbFactory = services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = clock.Now;
        var due = await db.Bookings.AsNoTracking()
            .Include(b => b.Values)
            .Include(b => b.Attributes).Include(b => b.FieldValues)
            .AsSplitQuery()
            .Where(b => b.IsLoan && b.HandedOverAt != null && b.CompletedAt == null && b.CancelledAt == null && b.OverdueNoticeSentAt == null
                        && b.UserId != null && b.End <= now)
            .OrderBy(b => b.End)
            .ToListAsync(ct);
        var handled = 0;
        foreach (var booking in due)
        {
            var sentAt = clock.UtcNow;
            var claimed = await db.Bookings
                .Where(b => b.Id == booking.Id && b.OverdueNoticeSentAt == null && b.CompletedAt == null && b.End == booking.End)
                .ExecuteUpdateAsync(u => u.SetProperty(b => b.OverdueNoticeSentAt, sentAt), ct);
            if (claimed == 0)
            {
                continue;
            }

            handled++;
            if (emailOptions.CurrentValue.Enabled
                && await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == booking.UserId, ct) is { } user)
            {
                var resource = booking.ResourceId is { } id ? await resources.GetAsync(id, ct) : null;
                await sender.SendAsync(EmailTypes.LoanOverdue, booking, user, actedBy: null, ct: ct,
                    lateFee: resource is { LateFeeKind: not Bookables.LateFeeKind.None } ? resource : null);
            }
        }

        return handled;
    }

    /// <summary>
    /// Event registration reminders under the same rules as booking reminders: registered, reminder wanted, event scheduled and not
    /// started, start within the lead time, start known to the registration before the lead time began. Claimed like bookings.
    /// </summary>
    private async Task<int> SendDueRegistrationsAsync(IServiceProvider services, ApplicationDbContext db, LocalClock clock, int lead,
        CancellationToken ct)
    {
        var sender = services.GetRequiredService<Events.RegistrationEmailSender>();
        var now = clock.Now;
        var horizon = now.AddMinutes(lead);
        var candidates = await db.EventRegistrations.AsNoTracking()
            .Include(r => r.Event)
            .Where(r => r.SendReminder && r.Status == Events.EventRegistrationStatus.Registered && r.ReminderSentAt == null
                        && r.Event!.Status == Events.EventStatus.Scheduled && r.Event.Start > now && r.Event.Start <= horizon)
            .ToListAsync(ct);
        var due = candidates.Where(r => r.ScheduledAt < r.Event!.Start.AddMinutes(-lead)).OrderBy(r => r.Event!.Start).ToList();
        var handled = 0;
        foreach (var registration in due)
        {
            var sentAt = clock.UtcNow;
            var start = registration.Event!.Start;
            var claimed = await db.EventRegistrations
                .Where(r => r.Id == registration.Id && r.ReminderSentAt == null && r.SendReminder
                            && r.Status == Events.EventRegistrationStatus.Registered && r.ScheduledAt == registration.ScheduledAt
                            && r.Event!.Status == Events.EventStatus.Scheduled && r.Event.Start == start)
                .ExecuteUpdateAsync(u => u.SetProperty(r => r.ReminderSentAt, sentAt), ct);
            if (claimed == 0)
            {
                continue;
            }

            handled++;
            await sender.SendReminderAsync(registration.Event!, registration, ct);
        }

        return handled;
    }
}
