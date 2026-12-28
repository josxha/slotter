using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Events;

namespace Slotter.Payments;

/// <summary>
/// Confirms a booking or registration awaiting payment in the save that adds a <see cref="PaymentStatus.Paid"/> entry for it. Payments
/// are written on many paths (marked paid, wallet, budget charge, change of a booking); hooking the save covers all of them. The confirmed
/// items are collected in <see cref="ApplicationDbContext.Confirmed"/>; the caller records them and sends the emails after committing.
/// Items being saved for the first time have no deadline yet and are confirmed by their service (see <see cref="PaymentConfirmation"/>).
/// </summary>
public sealed class PaymentConfirmationInterceptor : SaveChangesInterceptor
{
    public static readonly PaymentConfirmationInterceptor Instance = new();

    private PaymentConfirmationInterceptor()
    {
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is ApplicationDbContext db)
        {
            await ConfirmAsync(db, cancellationToken);
        }

        return result;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is ApplicationDbContext db)
        {
            ConfirmAsync(db, CancellationToken.None).GetAwaiter().GetResult();
        }

        return result;
    }

    private static async Task ConfirmAsync(ApplicationDbContext db, CancellationToken ct)
    {
        db.ChangeTracker.DetectChanges();
        var paid = db.ChangeTracker.Entries<Payment>()
            .Where(e => e.State == EntityState.Added && e.Entity.Status == PaymentStatus.Paid)
            .Select(e => e.Entity)
            .ToList();
        foreach (var payment in paid)
        {
            if (payment.BookingId is { } bookingId
                && await db.Bookings.FindAsync([bookingId], ct) is { IsAwaitingPayment: true } booking)
            {
                booking.ConfirmedAt = payment.At;
                db.Confirmed.Add(PaymentSubject.Booking(bookingId));
            }
            else if (payment.EventRegistrationId is { } registrationId
                     && await db.EventRegistrations.FindAsync([registrationId], ct) is { IsAwaitingPayment: true } registration)
            {
                registration.ConfirmedAt = payment.At;
                db.Confirmed.Add(PaymentSubject.Registration(registrationId));
            }
        }
    }
}
