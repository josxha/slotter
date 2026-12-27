## Context

- Cancelling is `EventService.CancelAsync`: one transaction sets the status, removes blocks, cancels bookings (`SyncEventBookingsAsync`), cancels registrations and ends waiting-list entries (`CancelAllAsync`), adds a history entry; afterwards it records the event log entry and sends emails. It needs a `ClaimsPrincipal` with "Manage events".
- `WaitingListService` runs `EventRegistrationService.ProcessAsync` every minute (ends waiting-list entries at the start, fills free places).
- Event start and end are fixed after creation (`fix-event-period`), so the deadline of an event never moves.
- History entries with `ActorId = null` are shown as "deleted user"; the reason is stored as text.
- Registration emails build their lines in a callback evaluated in the recipient's culture.

## Goals / Non-Goals

**Goals:** one cancellation path for manual and automatic cancellations; reasons localized per reader; check each event once.

**Non-Goals:** a general scheduler; configurable reason text.

## Decisions

1. **Data**: `Event` and `EventTemplate` get `MinimumParticipants` (int?), `MinimumLeadAmount` (int?) and `MinimumLeadUnit` (`TimeUnit` Minutes/Hours/Days, stored as string). The deadline is `Start − lead`, computed in a domain helper (`EventMinimum`) that is free of EF Core and unit-tested. Days count on the wall clock (Wednesday 14:00 for Friday 14:00, also across a daylight saving switch); minutes and hours count real time, so they are subtracted in UTC. Alternative: store the deadline as a time; rejected because templates need the relative value and the form edits amount and unit.
2. **Checked marker**: `Event.MinimumCheckedAt` (DateTime?) is set when the run finds the minimum reached. The run only looks at scheduled events with a minimum, no marker and `Start > now`; it filters by deadline in memory (few candidates). Without the marker a later drop below the minimum would cancel the event in the next minute, against "Minimum reached". Changing minimum or deadline before the deadline clears the marker.
3. **Shared cancel core**: extract the transaction and the follow-up steps of `CancelAsync` into private `CancelInTransactionAsync(db, Event, actorId?, reason?)` and `NotifyCancelledAsync(actor?, cancellation)`. `CancelAsync` checks permission and input as today; a new `CancelBelowMinimumAsync` (called from the per-minute run) passes no actor. Alternative: a system `ClaimsPrincipal`; rejected because it would need a fake user with all permissions.
4. **Automatic marker and reason**: `Event.CancelledAutomatically` (bool) with `CancellationReason = null`. Pages, emails and the history render the resx text `Event_MinimumNotReached` in the reader's language. History: new `EventChangeKind.AutoCancelled` (fits the 16-character column), shown as "cancelled" with "automatic" as actor. The event's bookings are cancelled without actor too; their details and history show "automatic". Registrations ended by the cancellation get the event's cancellation time, so only they show the automatic reason, not registrations cancelled earlier. Event log: new type `EventCancelledAutomatically` with template `Event_Resources_EventCancelledAutomatically` (en, de) and no actor.
5. **Responsible user email**: the existing `EventCancelled` email; the "cancelled by" line is replaced by "cancelled automatically" when there is no actor. Reason line localized in the callback.
6. **Run**: `ProcessAsync` (or a sibling called by `WaitingListService`) first handles minimums, then waiting lists, so cancelled events end their waiting lists in the same run. Same read-without-lock shortcut when nothing is due.
7. **Checks**: `EventMinimum.Validate` (called by `EventService`) validates minimum/deadline (range, < places, registration on, deadline in the past only when minimum or lead changed). Turning registration off in the form clears the minimum; the service rejects a minimum with registration off. History: a change of minimum or deadline is part of the field "registration settings".
8. **Backups**: new columns added to the events and event templates sections; older backups restore with null values.

## Risks / Trade-offs

- [Server down at the deadline] → the next run after restart still cancels as long as the event has not started; after the start nothing happens (documented by "has not started").
- [Crash between commit and notifications] → the emails and event log entries of that cancellation are lost, as for a manual cancellation; nobody notices because no person cancelled. Accepted for now.
- [One event fails in the run] → the run logs it and continues with the next event; the failed event is tried again in the next minute.
- [Run and a registration at the same time] → the check and the cancellation run in one transaction under `WriteLock`, so the count is consistent with concurrent registrations.

## Migration Plan

EF Core migration `AddEventMinimumParticipants` adds nullable columns and `CancelledAutomatically` (default false). Existing events have no minimum. Rollback: drop the columns.
