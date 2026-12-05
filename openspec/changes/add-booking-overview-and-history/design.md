## Context

Bookings are visible to the user they are for, the booking user, holders of "book for others" and administrators. `/bookings` has the tabs "mine" and "made for others". Changes are recorded in the event log with field names only; the booking stores `ChangedAt` and `ChangedById` of the last change.

## Goals / Non-Goals

**Goals:** a viewing right separate from booking rights; a list of all bookings; a readable change history per booking.

**Non-Goals:** resource calendar without personal data (later change); export; restoring old versions.

## Decisions

### D1 Permission `ViewBookings`
New constant in `Permissions.All` with resx `Permission_ViewBookings` ("View bookings"/"Buchungen ansehen") and description. `BookingService.MaySee`: user the booking is for, booking user, `ViewBookings` or administrator. `BookForOthers` is no longer part of the rule.
- Why: viewing personal data and acting for others are different tasks; a front desk may need to look up bookings without booking for others. Cancel and change rights stay with `BookForOthers`; they need the booking to be visible.
- Alternative: `BookForOthers` implies viewing. Rejected because it couples two tasks; roles combine permissions instead.

### D2 All bookings list
`BookingService.GetAllAsync(actor, BookingFilter, skip, take)` returns a page and the total count; null result if the actor lacks `ViewBookings`. `MudTable` with `ServerData`. User search matches username, email and full name (case-insensitive, like the user list).

### D3 History table
`BookingChanges`: `Id`, `BookingId` (cascade delete), `At` (UTC), `ActorId` (nullable, foreign key to the user with `ON DELETE SET NULL`), `Kind` (`Created`, `Changed`, `Cancelled`), `Fields` (JSON: list of `{ Field, Before: string[], After: string[] }`). Written in the same transaction as the booking change. Resource deletion writes `Changed` with field `Resources` and the deleting user as actor; bookings deleted with the resource lose their history with them.
- Field values are stored as lines: interval as two invariant ISO timestamps (formatted on display in the viewer's culture), resources as one line per resource `Name (Option: Value, …)`, note split at line breaks, attributes as `Label: Value` in the booking culture, reminder `true`/`false` (localized on display).
- A change without any changed field saves nothing, writes no entry and sends no email.
- Resources are compared by their current name with option values. If a resource was renamed after booking, the next change of the booking also lists "Resources" with the old and the new name.
- Why JSON in one column: entries are only read per booking and displayed as a whole; no queries on single fields.
- Why separate from the event log: the event log has retention and serves operators; the history belongs to the booking and lives as long as it. The event log keeps its field names.

### D4 Diff display
Pure `LineDiff.Compute(before, after)` (longest common subsequence) returns lines marked unchanged, removed or added. The details page shows the entries in a `MudExpansionPanels`; an expanded change shows one block per field with removed lines (`−`, red) and added lines (`+`, green).
- Why a line diff for all fields: one display rule; for single-value fields it shows old and new as one red and one green line; for notes and lists unchanged lines give context.

## Risks / Trade-offs

- [Staff roles that relied on "book for others" lose access to bookings of others] → Release note and docs; administrators add "View bookings" to these roles. No deployment exists yet.
- [History grows per change] → A few rows per booking; deleted with the booking.

## Migration Plan

Migration `AddBookingChanges` creates the table with an index on `BookingId`. Existing bookings have no entries; the details page shows an empty history.
