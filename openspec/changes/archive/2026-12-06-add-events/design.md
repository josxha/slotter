## Context

Blocked times (`BlockedTime`, `BlockedTimeResource`) already block instances of resources: `BookingService` adds them to the instance check and to free start times, the booking page lists them with their reason, and `BlockedTimeService` finds conflicting bookings (`BlockedTimeConflicts.Find`) and cancels the chosen ones (`BookingService.CancelForBlockedTimeAsync`, `NotifyBlockedTimeCancellationsAsync`). The booking calendar (separate change) shows blocked times with their reason. An event needs the same occupation plus its own data, and later registrations.

## Goals / Non-Goals

**Goals:**
- Events with free start and end times that occupy resources exactly like blocked times, without a second conflict path.
- Data that a later registration change can build on (places, status, description).

**Non-Goals:**
- Registration, participant list, attendance, role after attendance, registration questions, reminders and emails to participants.
- Recurring events, templates, a public event list or dashboard.

## Decisions

### D1 Events occupy resources through bookings and blocked times
`EventResource(EventId, ResourceId, Mode Use|Block, Instances?)` stores the selection. A used resource becomes n single-item `Booking`s (`Booking.EventId`, nullable FK) for the responsible user; a blocked resource becomes one `BlockedTime` (`BlockedTime.EventId`, nullable FK, cascade delete) with the event name as reason. Saving an event reconciles both in the same transaction: existing bookings get the new interval and user (history "changed"), surplus ones are cancelled, missing ones added. Cancelling the event cancels its bookings and deletes its blocked times. Booking checks, free start times, booking page notes, booking lists and the booking calendar work unchanged.
- Alternative: one occupation table read by every conflict query. Rejected: duplicates the booking and blocked-time logic in `BookingService` and in the booking calendar, and used resources would not appear as usage.
- One booking per instance and resource: a booking item stands for one instance, and single-item bookings keep resource deletion and history simple.
- Price 0: the responsible user does not pay for an event. `Event.Fee` (decimal?, currency `App:Currency`) is stored and shown now and charged to participants by the registration change.

### D2 Availability check before conflicts
For each resource, the blocked instances of all other blocked times and the bookings of other events (excluding the event's own) plus the event's instances are checked with `BookingConflicts.Check` against the resource's instances. A violation returns a problem naming the blocking blocked times or events; other bookings are ignored here and handled in D3. Blocked times stay free to overlap each other; the check applies only when an event is saved.

### D3 Conflicting bookings reuse the blocked-time flow
`BlockedTimeService.ConflictsAsync` and `ConflictingAsync` become internal helpers usable per resource with an instance count and an excluded set of blocked-time ids (the event's own blocked times when changing). The event's used instances count as blocked intervals in this search, and its own bookings are excluded from the booking list. `EventService.SaveAsync` follows `BlockedTimeService.SaveAsync`: validate, availability (D2), conflicts, choices, save under the write lock, cancel chosen bookings with `BlockedTimeCause` carrying the event name as reason. The conflict list becomes a shared component `BookingConflictPanel` used by both forms.

### D4 Status and version
`Event.Status` (`Scheduled`, `Cancelled`), `CancelledAt`, `CancelledById`, `CancellationReason`. Optimistic check with `ChangedAt` as for blocked times. Changes after the end are rejected; ended events and cancelled events open read-only.

### D5 Naming
Namespace `Slotter.Events`, entity `Event`, service `EventService`, pages under `Components/Pages/Events`, permission `ManageEvents`. Event log types `EventTypes.Resources.EventCreated/Changed/Cancelled/Deleted` in category "Resources" next to the blocked time types, subject type `Event`; a new category would need its own filter entry for four types. The list filter is `EventListFilter`, because `EventFilter` exists in the event log. The business event log keeps its name; code comments say "event log entry" for those.

### D6 Responsible user and emails
`ResponsibleUserId` and `CreatedById` are nullable FKs with `SetNull`, so deleted accounts keep the event. Validation requires an active account on save. Email types `EventAssigned` and `EventCancelled` go through `IEmailService` in the UI culture of the acting request (no per-user language exists), only when the recipient is not the acting user.

### D6a Event bookings in BookingService
`CreateForEventAsync`-style internal methods run `BookingPolicy` for the responsible user as booking user and user the booking is for, keeping only access, self-booking and opening-hours violations (slot boundary, minimum duration and option rules are dropped), plus the instance limit; they set price 0, `SendReminder = false`, and do not send emails or record booking events. Public `CancelAsync`/`ChangeAsync` reject bookings with `EventId`. `BookingDeletionParticipant` keeps event bookings on account deletion (user set to null). Resource deletion deletes event bookings without the cancellation email.

### D7 Copy
`/events/new?copy={id}` loads the event into the form model; the save path is the normal create.

### D8 Resource deletion
`ResourceService` already removes the resource from blocked times on deletion. The event's `BlockedTime` and bookings for that resource are deleted by the same cascade. The resource page calls `EventService.DeleteResourceAsync`, which passes a hook to `BookingService.DeleteResourceAsync` that bumps `ChangedAt` of affected events in the deletion transaction, and records "event changed" after the commit. `BookingService` does not depend on `Slotter.Events`. Events without resources remain.

## Risks / Trade-offs

- [Blocked time edited directly] → `BlockedTimeService` rejects save, end now and delete for blocked times with `EventId`, and the list shows them read-only.
- [Event name changes] → reason of its blocked times is updated on save; existing cancellation emails keep the old name.
- [Booking calendar branch also touches navigation] → only `AdminNavGroup` gets a line here; no shared migration.

## Migration Plan

EF Core migration `AddEvents`: table `Events`, nullable column `BlockedTimes.EventId` with index and cascade delete. Existing blocked times keep `EventId` null.

### D9 Blocked times over event bookings
A blocked time saved over bookings of an event does not list them as affected bookings: cancelling them there would leave the event inconsistent. They count as occupied instances and stay like kept bookings. Alternative rejected: reject the blocked time; that would block urgent maintenance.
