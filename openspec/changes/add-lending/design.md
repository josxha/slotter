# Design

## Context

Bookings already carry prices per hour and per day, payments (manual, budget, wallet), feedback fields and completion (`BookingService.Completion.cs`), history and conflicts. Resources and groups share settings through `ResourceOverrides`. Reminders run in `BookingReminderService`. Main is at backup format 21 and decision 072; open pull request #226 claims format 22 and decision 073.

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
3. **Early return frees the resource.** Completing a loan sets `Booking.ReturnedAt`; conflict queries use `min(End, ReturnedAt)` (`Booking.OccupiedEnd`, translatable expression). `CompletedAt` is not used because it is shared with ordinary completion, which does not free time. A return before the start sets `ReturnedAt = Start`. Queries use `BookingQueries.Occupied()`. `ReturnedAt` is local time like `Start`/`End` because it is compared with them; the other timestamps stay UTC. `End` stays the agreed end, so the price is unchanged and history keeps the agreement.
4. **Lending settings are a resource override group.** `Lendable`, `LateFeeKind` (None, Amount, Factor), `LateFee` (amount or factor by kind) and `LateFeeUnit` live in `BookingSettings` and are overridden together (`ResourceOverrides.Lending`), like the opening hours.
5. **Price per week.** `PriceUnit.Week` and `Booking.PricePerWeek`; `ResourceRules` sums per unit as today. `PriceField` gets the third unit. Price per week is 0 for existing rows.
6. **Hand-over fields are booking fields with `FieldPhase.HandOver`.** Answers are stored like feedback answers with a phase marker, so label/value snapshots, history and the checklist type are reused.
7. **Free-text devices** are a `List<string>` column (jsonb) on `Booking`, validated in the booking rules (20 lines, 200 characters).
8. **Extension** is its own operation `BookingService.ExtendAsync`, not the change path: only the end changes, own loans may be extended by their user, and a handed-over loan cannot be changed otherwise. Rules are checked for the whole interval (interval, opening hours, access, bookability), conflicts only for the added time. Price is recomputed from stored prices (without a resource: `ManualPrice += added amount`). The payment for the added amount is written in the same transaction as the new end; if it does not cover the added amount, nothing is saved. Payment choices: a loan charged to a budget is charged to it again (budget required); otherwise the wallet must cover the whole added amount, or staff record a manual payment (optionally using the wallet balance first) with optional payment details. This keeps "paid when extending" without a pending state. The booking form (`ChangeAsync`) changes a loan only while reserved and only to a lendable resource (`BookingPolicy.LoanChangeProblem`).
12. **Loans without a resource** make `Booking.ResourceId` nullable and add `Booking.ManualPrice` (null = free). Total = `ManualPrice ?? 0` (+ late fee, which stays 0). The stored resource name is the devices joined (`LoanRules.NameOf`, cut to the resource name length), so lists, emails and the event log name the loan without special cases. Restoring a backup still requires the resource of a booking that has one. Conflict, opening hours and rule checks are skipped when `ResourceId` is null. Every query that joins resources (lists, calendar, statistics, backups, feed) handles null; calendar and statistics leave these loans out. Alternative: a hidden placeholder resource. Rejected: it would need instances, appear in resource lists and distort statistics.
9. **Late fee** is stored on the booking (`LateFee`, 0 when waived or in time) when it is returned; `Total` adds it. It is calculated from the resource's current settings at return. On a loan charged to a budget the fee raises the charge, also beyond the budget's amount, because a booking is charged to one budget as a whole and a return must not fail. Amount: `ceil(overdue / unit) × amount`. Factor: overdue rounded up to the slot length, priced with the stored prices, times factor, rounded to 2 decimals.
10. **Overdue email** by `BookingReminderService` (same minute loop): lent loans with `End <= now`, not completed, `OverdueNoticeSentAt` null → send `EmailTypes.LoanOverdue`, set the timestamp.
11. **Permission.** "Complete bookings" covers hand-over; staff do both. A separate permission would only be needed if hand-over and return were done by different people.

## Risks / Trade-offs

- [Overdue loan and next booking overlap] → shown as overdue on `/loans`; blocking is out of scope.
- [Nullable `ResourceId` touches many queries] → covered by the full test suite; calendar/statistics/feed filter `ResourceId != null` explicitly.
- [Backup format number taken by parallel PRs] → take the next free number when merging; upgrade step only adds defaults.
- [`require-payment-to-confirm` changes booking saving] → whichever merges second rebases; extension and late fee only add open amounts, which that change keeps confirmed.

## Migration Plan

EF migration `AddLending` adds the columns with defaults (not lendable, not a loan, price per week 0, no late fee, devices `[]`) and makes `Bookings.ResourceId` nullable. Backup format 22 (`AddLendingUpgrade` from 21) fills the same defaults. Decision log entry 074. Existing "on site" / "lending" options stay; operators convert by hand.
