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
2. **Confirm where payments are written.** A helper in `Slotter/Payments` (`PaymentConfirmation`, free of EF Core) decides from amount and paid sum whether an entry is confirmed. The services that add payments (booking, registration, wallet pay-later, mark as paid, budget charge, promotion) call it in the same transaction and set `ConfirmedAt`; they record the event and queue the email after the save. `ConfirmedAt` is never cleared.
3. **Deadline.** `PaymentOptions.Deadline` (`Payments:Deadline`, `TimeSpan`, default 24 h). `PaymentDueAt = min(savedAt + Deadline, start)`; promotions count from the promotion. Staff changes of the start clamp it.
4. **Expiry job.** A `PaymentExpiryService` (`BackgroundService`, `PeriodicTimer` 1 min, `TimeProvider`) cancels entries with `PaymentDueAt <= now` and `ConfirmedAt` null through the existing cancel paths with system actor and reason "not paid in time", so wallet refunds and the handling of freed places run unchanged.
5. **Emails.** New email types `BookingConfirmed`, `RegistrationConfirmed`, `PaymentExpired`. Existing confirmation emails get an "awaiting payment" block with amount and deadline. Reminders skip awaiting entries.
6. **Migration.** Existing rows: `ConfirmedAt = CreatedAt` / `RegisteredAt`, `PaymentDueAt` null. Waiting-list entries are not affected. Backup format gets the two columns; older backups import as confirmed.
7. **Events.** `booking confirmed` and `registration confirmed` event types; expiry is recorded as the existing cancellation event with the reason.

## Risks / Trade-offs

- [A deadline at the start means a place taken shortly before an event and not paid frees only at the start] → operators choose a shorter `Payments:Deadline`; open question below.
- [Self-service bookings without wallet or budget always wait for staff] → intended; operators set `Payments:Deadline` to their desk hours.
- [Expiry job runs up to a minute late] → acceptable; the spec allows "within a minute".
- [Two writers confirm at once (wallet pay-later and mark as paid)] → serialized by `WriteLock`; confirmation is idempotent.

## Open Questions

- Default of `Payments:Deadline` (24 hours proposed) and whether the deadline should end some time before the start instead of at the start.
