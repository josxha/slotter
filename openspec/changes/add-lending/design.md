# Design

## Context

Bookings already carry prices per hour and per day, payments (manual, budget, wallet), feedback fields and completion (`BookingService.Completion.cs`), history and conflicts. Resources and groups share settings through `ResourceOverrides`. Reminders run in `BookingReminderService`. Main is at backup format 20 and decision 071; open pull requests #226/#227 and the quizzes change also claim numbers.

## Goals / Non-Goals

**Goals:**
- A loan reuses the booking: conflicts, prices, payments, completion, history, emails.
- One background job sends overdue emails.

**Non-Goals:**
- A separate loan entity.
- Blocking later bookings while a loan is overdue.

## Decisions

1. **A loan is a booking of a lendable resource.** `Booking.IsLoan` is set when the booking is created from the resource's effective `Lendable` (not for event bookings) and never recomputed. Alternative: a `Loan` table referencing a booking or free text only. Rejected: duplicates conflicts, prices and payments, and "not booked or lent otherwise" needs one conflict source.
2. **State is derived, not stored.** From `CancelledAt`, `HandedOverAt`, `CompletedAt`, `End` and the clock: reserved, not picked up (reserved and ended), lent, overdue, returned. Avoids a status column that a job would have to keep in sync.
3. **Early return frees the resource.** Conflict queries use `ReturnedEnd = min(End, CompletedAt)` for loans (computed in the query, `CompletedAt` already exists). `End` stays the agreed end, so the price is unchanged and history keeps the agreement.
4. **Lending settings are a resource override group.** `Lendable`, `LateFeeKind` (None, Amount, Factor), `LateFeeAmount`, `LateFeeUnit`, `LateFeeFactor` live in `ResourceSettings` and are overridden together (`ResourceOverrides.Lending`), like the opening hours.
5. **Price per week.** `PriceUnit.Week` and `Booking.PricePerWeek`; `ResourceRules` sums per unit as today. `PriceField` gets the third unit. Price per week is 0 for existing rows.
6. **Hand-over fields are booking fields with `FieldPhase.HandOver`.** Answers are stored like feedback answers with a phase marker, so label/value snapshots, history and the checklist type are reused.
7. **Free-text devices** are a `List<string>` column (jsonb) on `Booking`, validated in the booking rules (20 lines, 200 characters).
8. **Extension** is a change of `End` through the existing change path with an extension flag that lets the loan's user change only the end of their own loan. Price is recomputed from stored prices (without a resource: `ManualPrice += added amount`). The payment for the added amount (wallet transaction, budget charge or manual payment snapshot) is written in the same transaction as the new end; if it does not cover the added amount, nothing is saved. This keeps "paid when extending" without a pending state.
12. **Loans without a resource** make `Booking.ResourceId` nullable and add `Booking.ManualPrice` (null = free). Total = `ManualPrice ?? 0` (+ late fee, which stays 0). Conflict, opening hours and rule checks are skipped when `ResourceId` is null. Every query that joins resources (lists, calendar, statistics, backups, feed) handles null; calendar and statistics leave these loans out. Alternative: a hidden placeholder resource. Rejected: it would need instances, appear in resource lists and distort statistics.
9. **Late fee** is stored on the booking (`LateFee`, `LateFeeWaived`) when it is completed; `Total` adds it. Amount: `ceil(overdue / unit) × amount`. Factor: overdue rounded up to the slot length, priced with the stored prices, times factor, rounded to 2 decimals.
10. **Overdue email** by `BookingReminderService` (same minute loop): lent loans with `End <= now`, not completed, `OverdueNoticeSentAt` null → send `EmailTypes.LoanOverdue`, set the timestamp.
11. **Permission.** "Complete bookings" covers hand-over; the desk does both. A separate permission would only be needed if hand-over and return were done by different people.

## Risks / Trade-offs

- [Overdue loan and next booking overlap] → shown as overdue on `/loans`; blocking is out of scope.
- [Nullable `ResourceId` touches many queries] → covered by the full test suite; calendar/statistics/feed filter `ResourceId != null` explicitly.
- [Backup format number taken by parallel PRs] → take the next free number when merging; upgrade step only adds defaults.
- [`require-payment-to-confirm` changes booking saving] → whichever merges second rebases; extension and late fee only add open amounts, which that change keeps confirmed.

## Migration Plan

EF migration adds the columns with defaults (not lendable, not a loan, price per week 0, no late fee). Backup upgrade step fills the same defaults. Existing "on site" / "lending" options stay; operators convert by hand.
