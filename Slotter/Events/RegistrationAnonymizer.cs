using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Events;

/// <summary>
/// Removes the participant, answers, cancellation reason and acting users from registrations. Status, fee, payment and completion
/// marks stay for statistics; payments lose their acting users. Used by account deletion and data cleanup.
/// </summary>
public static class RegistrationAnonymizer
{
    public static IQueryable<EventRegistration> WithPersonalData(ApplicationDbContext db, IQueryable<EventRegistration> registrations) =>
        // Answers are only stored together with a participant and removed with it, so the user id covers them.
        registrations.Where(r => r.UserId != null || r.CancelledById != null || r.CompletedById != null || r.CancellationReason != null
                                 || db.Payments.Any(p => p.EventRegistrationId == r.Id && p.ById != null));

    /// <summary>
    /// Anonymizes the registrations that still hold personal data and deletes waiting-list entries, which keep nothing worth counting;
    /// returns their number. Call inside a transaction.
    /// </summary>
    public static async Task<int> AnonymizeAsync(ApplicationDbContext db, IQueryable<EventRegistration> registrations, CancellationToken ct)
    {
        // Entries with payments of an earlier registration in the same row are anonymized instead, so the payments stay.
        var deleted = await registrations
            .Where(r => (r.Status == EventRegistrationStatus.Waiting || r.Status == EventRegistrationStatus.WaitingEnded)
                        && !db.Payments.Any(p => p.EventRegistrationId == r.Id))
            .ExecuteDeleteAsync(ct);
        var ids = await WithPersonalData(db, registrations).Select(r => r.Id).ToListAsync(ct);
        if (ids.Count == 0)
        {
            return deleted;
        }

        // Answers is a JSON column; load and save so the value converter writes it.
        var rows = await db.EventRegistrations.Where(r => ids.Contains(r.Id)).ToListAsync(ct);
        foreach (var r in rows)
        {
            r.UserId = null;
            r.CancelledById = null;
            r.CompletedById = null;
            r.CancellationReason = null;
            r.Answers = [];
            if (r.Status == EventRegistrationStatus.Waiting)
            {
                r.Status = EventRegistrationStatus.WaitingEnded;
            }
        }

        await db.SaveChangesAsync(ct);
        await db.Payments.Where(p => p.EventRegistrationId != null && ids.Contains(p.EventRegistrationId.Value))
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ById, (string?)null), ct);
        return deleted + rows.Count;
    }
}

/// <summary>
/// Registrations of a deleted account: for events that have not started they are deleted, freeing the place. For started or past
/// events they are deleted with "delete owned data", otherwise anonymized.
/// </summary>
public sealed class RegistrationDeletionParticipant(Slotter.Bookings.LocalClock clock) : IUserDeletionParticipant
{
    public async Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
    {
        var now = clock.Now;
        var own = db.EventRegistrations.Where(r => r.UserId == user.Id);
        await own.Where(r => r.Event!.Start > now).ExecuteDeleteAsync(ct);
        if (deleteOwnedData)
        {
            await own.ExecuteDeleteAsync(ct);
        }
        else
        {
            await RegistrationAnonymizer.AnonymizeAsync(db, own, ct);
        }
    }
}
