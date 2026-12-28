# Design

## Context

- Payments are status snapshots (`Payment`) per booking or registration; the wallet adds `WalletTransaction`s and refunds through `WalletRefundInterceptor` (decision 071, change `add-user-wallet`).
- Writing transactions are serialized by `WriteLock`; instance and place checks run in the saving transaction, so concurrent saves already resolve to "first saved wins".
- Background jobs run every minute with `PeriodicTimer` and `TimeProvider` (e.g. `WaitingListService`); `BookingReminderService` sends reminders.
- `Payment.Provider` exists for online providers and stays unused here.

## Goals / Non-Goals

**Goals:**
- Validity of bookings and registrations depends on payment, without changing how payments are recorded.
- Awaiting entries hold capacity with no new conflict logic.
- An online provider (#65) can later confirm by adding a payment.

**Non-Goals:**
- Payment providers, checkout sessions, deadlines per resource or event, manual deadline extension.

## Decisions

1. **State as two timestamps.** `Booking` and `EventRegistration` get `ConfirmedAt` (nullable) and `PaymentDueAt` (nullable). Awaiting = not cancelled, `ConfirmedAt` null. No new status enum: cancellation stays `CancelledAt` / `Cancelled`, so every existing conflict and place query keeps counting awaiting entries. Alternative: a status column; rejected because every query on `CancelledAt` / `Status` would need review.
2. **Confirm when a paid payment is saved.** `PaymentConfirmation` in `Slotter/Payments` (free of EF Core) holds the rules: awaiting, expired, deadline. Saving a new entry sets `ConfirmedAt` when nothing is open (amount 0, budget charge, wallet covering it, event bookings) and `PaymentDueAt` otherwise. Later confirmation comes from `PaymentConfirmationInterceptor`, a `SaveChangesInterceptor` registered after `WalletRefundInterceptor`: when a `Payment` snapshot with status paid is added for an awaiting entry, it sets `ConfirmedAt` to the payment time and notes the entry on the context. The services read that list after the commit and record the event and send the email. So mark as paid, wallet pay-later, budget charge and later online providers confirm without their own code. A change of a booking to a total of 0 confirms it in `BookingService.ChangeAsync`. `ConfirmedAt` is never cleared. Alternative: confirm in each service; rejected because every payment path would need it.
3. **Deadline.** `PaymentOptions.Deadline` (`Payments:Deadline`, `TimeSpan`, default 24 h). `PaymentDueAt = min(savedAt + Deadline, start)`, never before saving. A change of the start clamps it to the new start. There are no promotions from the waiting list (change `notify-on-free-places`); registering from it counts like a new registration.
4. **Expiry in the existing minute job.** `WaitingListService` already runs every minute; before processing waiting lists it calls `BookingService.ExpireUnpaidAsync` and `EventRegistrationService.ExpireUnpaidAsync`. They cancel entries with `PaymentDueAt <= now` and `ConfirmedAt` null in one transaction without acting user; `WalletRefundInterceptor` refunds wallet payments and the same run announces freed places. "Not paid in time" is not stored: an entry cancelled without actor at or after its deadline while unconfirmed is `ExpiredUnpaid`. Alternative: a separate `PaymentExpiryService`; rejected because a second timer would announce freed places a minute later.
5. **Emails.** New email types `BookingConfirmed`, `BookingPaymentExpired`, `EventRegistrationConfirmed`, `EventRegistrationPaymentExpired`. The booking and registration emails get an "awaiting payment until …, … open" line. The booking email subject becomes "Booking saved", since a saved booking may still await payment. Reminders skip awaiting entries.
6. **Migration.** Existing rows: `ConfirmedAt = CreatedAt` / `RegisteredAt`, `PaymentDueAt` null. Waiting-list entries are not affected. Backup format gets the two columns; older backups import as confirmed.
7. **Events.** `booking confirmed`, `registration confirmed`, `booking not paid in time` and `registration not paid in time` event types. Expiry gets its own types instead of the cancellation events, because their templates name an acting user and expiry has none.

## Risks / Trade-offs

- [A deadline at the start means a place taken shortly before an event and not paid frees only at the start] → operators choose a shorter `Payments:Deadline`; open question below.
- [Self-service bookings without wallet or budget always wait for staff] → intended; operators set `Payments:Deadline` to how fast they confirm payments.
- [Expiry job runs up to a minute late] → acceptable; the spec allows "within a minute".
- [Two writers confirm at once (wallet pay-later and mark as paid)] → serialized by `WriteLock`; confirmation is idempotent.

## Open Questions

- None. The person confirmed the default of 24 hours, capped at the start.
