## Context

Conflicts are computed per resource by `BookingConflicts.Check(instances, start, end, existing)` over `BookedInterval`s loaded in `BookingService.ConflictsAsync` and, for free start times, in the `SlotResource.Booked` list. Create and change run under the SQLite write lock (`BEGIN IMMEDIATE`) taken before the conflict query. Cancellation, history, event and email already exist in `BookingService`.

## Goals / Non-Goals

**Goals:**
- One conflict model for bookings and blocked times, used by booking, change, free start times and the blocked-time dialog.
- No automatic change of intervals: the user decides per booking.

**Non-Goals:**
- Recurrence, blocking per schedule, per-resource administrators.
- A history table for blocked times; the event log records changes.

## Decisions

### D1 Data model
`BlockedTime` (Id, Start, End nullable, Instances nullable = all, Reason, CreatedById nullable with SetNull, CreatedAt, ChangedAt as version) and `BlockedTimeResource` (BlockedTimeId, ResourceId, cascade on both sides). Index on (Start, End).
- Alternative: one row per resource (as Booked stores instances per series). Rejected: editing one blocked time for several resources would touch several rows and the list would repeat.

### D2 Blocked instances as intervals
For a resource, each blocked time contributes min(n, instances) copies of `BookedInterval(Start, End ?? DateTime.MaxValue)` to the list passed to `BookingConflicts.Check` and to `SlotResource.Booked`. The free-start algorithm and the instance check stay unchanged.
- Alternative: a separate "available instances over time" function. Rejected: two code paths for the same rule.
- `BookedInterval` gets an init property `BlockedTimeId`. If a conflicting interval has one, the problem code is `Blocked` (or `BlockedOpenEnd`) with period and `Reason`; `BookingProblemText` renders "<resource> is blocked <period>: <reason>" when the conflicting intervals contain a blocked time, otherwise the booking text.

### D3 Changing a kept booking
`ChangeAsync` adds blocked intervals only for resources whose interval changed or that were added. Unchanged items are checked against bookings only, as today.

### D4 Conflicting bookings for a blocked time
Pure function `BlockedTimeConflicts.Find(instances, blocked, bookings)` in `Slotter/BlockedTimes`: at the start of each blocked interval and each booking start inside it, count active blocked instances plus active bookings; if the sum exceeds the instances, all bookings active at that point conflict. Only bookings not cancelled and with End > now.

Conflicts of a change exclude bookings that already conflict with the stored version or with the other blocked times alone, so kept bookings are not listed again (`BlockedTimeService.ConflictsAsync` runs `Find` up to three times and subtracts).

### D5 Save with choices
`BlockedTimeService.SaveAsync(request, decisions)` where `decisions` maps listed booking ids to keep/cancel. Inside one `BEGIN IMMEDIATE` transaction: recompute conflicts; if the set of ids differs from `decisions.Keys`, return the new list and save nothing; otherwise save the blocked time, cancel the chosen bookings with `BookingService.CancelForBlockedTimeAsync` in the same transaction (skips deadline and permission checks, writes history), commit, then record events and send cancellation emails that name the blocked time.
- Alternative: cancel in a second request. Rejected: a crash between the two leaves cancelled bookings without blocked time.

### D6 Permission and page
`Permissions.ManageBlockedTimes`, pages `/blocked-times`, `/blocked-times/new`, `/blocked-times/{id}` under `Components/Pages/BlockedTimes`, entry in `AdminNavGroup` after "Resource options". Concurrent edits of one blocked time are rejected through `ChangedAt` like bookings.

### D7 Booking page
`BookingService` gets `GetBlockedTimesAsync(resourceIds, monthStart, monthEnd)` for the wizard note. The note is plain text above the calendar.

### D8 Deletion of resources and accounts
Resource deletion removes `BlockedTimeResource` rows and deletes blocked times without rows in the same transaction. Deleting an account sets `CreatedById` to null through the SetNull foreign key in both modes; no `IUserDeletionParticipant` is needed.

## Risks / Trade-offs

- [Open end as `DateTime.MaxValue`] → stays inside `BookedInterval`; never formatted, the UI checks `End is null`.
- [Kept bookings exceed instances] → intended; the list shows them only at save time. Staff contact the users.
- [Many resources × long period in the dialog] → conflict query limited to bookings overlapping the period, one query per resource as in `ConflictsAsync`.

## Migration Plan

EF Core migration `AddBlockedTimes` with the two tables. No data migration. Rollback: previous image with database backup (no downgrade, see operations).
