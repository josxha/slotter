using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Payments;

namespace Slotter.Wallets;

/// <summary>
/// Refunds payments from the wallet when a booking is cancelled or a registration is cancelled, removed or leaves the waiting list, in the
/// same save. Cancellations happen on many paths (own cancel, staff, blocks, cancelled events, waiting list end); hooking the save covers
/// all of them. The refund is logged in the same save, as the event recorder cannot be reached from here (decision 071).
/// </summary>
public sealed class WalletRefundInterceptor : SaveChangesInterceptor
{
    public static readonly WalletRefundInterceptor Instance = new();

    private WalletRefundInterceptor()
    {
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is ApplicationDbContext db)
        {
            await RefundAsync(db, cancellationToken);
        }

        return result;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is ApplicationDbContext db)
        {
            RefundAsync(db, CancellationToken.None).GetAwaiter().GetResult();
        }

        return result;
    }

    private static async Task RefundAsync(ApplicationDbContext db, CancellationToken ct)
    {
        db.ChangeTracker.DetectChanges();
        var ended = new List<(PaymentSubject Subject, string UserId, decimal Total, string? ActorId, DateTime At)>();
        foreach (var entry in db.ChangeTracker.Entries<Booking>())
        {
            if (entry.State == EntityState.Modified && entry.Entity is { CancelledAt: { } at, UserId: { } userId }
                && entry.OriginalValues.GetValue<DateTime?>(nameof(Booking.CancelledAt)) is null)
            {
                ended.Add((PaymentSubject.Booking(entry.Entity.Id), userId, entry.Entity.Total, entry.Entity.CancelledById, at));
            }
        }

        foreach (var entry in db.ChangeTracker.Entries<EventRegistration>())
        {
            if (entry.State == EntityState.Modified && entry.Entity is { UserId: { } userId } r
                && r.Status is EventRegistrationStatus.Cancelled or EventRegistrationStatus.WaitingEnded
                && entry.OriginalValues.GetValue<EventRegistrationStatus>(nameof(EventRegistration.Status))
                    is EventRegistrationStatus.Registered or EventRegistrationStatus.Waiting)
            {
                ended.Add((PaymentSubject.Registration(r.Id), userId, r.Fee ?? 0m, r.CancelledById, r.CancelledAt ?? DateTime.UtcNow));
            }
        }

        if (ended.Count == 0)
        {
            return;
        }

        var names = new Dictionary<string, string?>();
        foreach (var (subject, userId, total, actorId, at) in ended)
        {
            // The interceptor can be registered more than once on a context (e.g. options configured twice); refund once per save.
            if (db.ChangeTracker.Entries<WalletTransaction>().Any(e => e.State == EntityState.Added && e.Entity.Kind == WalletTransactionKind.Refund
                    && e.Entity.BookingId == subject.BookingId && e.Entity.EventRegistrationId == subject.RegistrationId))
            {
                continue;
            }

            var paid = await WalletLedger.PaidAsync(db, subject, ct);
            if (paid <= 0)
            {
                continue;
            }

            var latest = await PaymentLedger.LatestAsync(db, subject, ct);
            var manual = PaymentRules.Manual(latest, total, paid);
            WalletLedger.Add(db, userId, WalletTransactionKind.Refund, paid, subject, actorId, at);
            var before = PaymentRules.State(total, paid, latest);
            var after = PaymentRules.State(total, 0m, new Payment { ManualAmount = manual });
            if (latest is null || before.Status != after.Status || latest.ManualAmount != manual)
            {
                db.Payments.Add(new Payment
                {
                    BookingId = subject.BookingId, EventRegistrationId = subject.RegistrationId, Status = after.Status, At = at, ById = actorId,
                    ManualAmount = manual, Details = latest?.Details,
                });
            }

            db.EventLogEntries.Add(new EventLogEntry
            {
                OccurredAt = at,
                Level = EventLevel.Information,
                Category = EventCategory.Wallets,
                Type = EventTypes.Wallets.Refund,
                ActorUserId = actorId,
                ActorName = actorId is null ? null : await NameAsync(db, names, actorId, ct),
                SubjectType = SubjectTypes.User,
                SubjectId = userId,
                SubjectName = await NameAsync(db, names, userId, ct),
                Details = new Dictionary<string, string> { [EventDetailKeys.Amount] = paid.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) },
            });
        }
    }

    private static async Task<string?> NameAsync(ApplicationDbContext db, Dictionary<string, string?> names, string userId, CancellationToken ct)
    {
        if (!names.TryGetValue(userId, out var name))
        {
            name = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.UserName).FirstOrDefaultAsync(ct);
            names[userId] = name;
        }

        return name;
    }
}
