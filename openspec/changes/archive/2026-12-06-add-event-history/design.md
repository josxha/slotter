## Context

Bookings store their history in `BookingChanges` (kind, time, actor, changed fields as line lists) and show it with `BookingHistoryPanel`. Events record `EventCreated`, `EventChanged` and `EventCancelled` in the event log only.

## Decisions

### D1 Own table like bookings

`EventChange` mirrors `BookingChange`: `EventId` (cascade), `At` (UTC), `ActorId` (set null on account deletion), `Kind` (`Created`, `Changed`, `Cancelled`) and `Fields` as JSON list of `EventFieldChange(Field, Before, After)`. The event log is not reused: it is pruned by retention, filtered by permission and stores one text per entry.

### D2 Fields and line format

`EventHistory.Snapshot` returns lines per field, culture-independent; the panel formats them for display.

| Field | Lines |
|---|---|
| Name | the name |
| Interval | start and end as `yyyy-MM-ddTHH:mm` |
| Places | the number; none if not set |
| Fee | `0.00` invariant; none if free |
| Responsible | user name at the time of the change |
| Resources | `use:<n>:<name>` or `block:<n>:<name>` per resource, `<n>` = count or `all`, sorted by name |
| Description | one per line |
| Reason | cancellation reason, one per line (only in cancelled entries) |

Storing the user name instead of the id keeps the entry readable after the account is deleted.

### D3 Written in the change transaction

Entries are added in the same transaction as the save, cancellation or resource deletion, so a history entry exists exactly when the change was committed. A save without changed fields writes no entry. A resource deletion writes a changed entry per affected event with the deleting user as actor.

### D4 Shared diff component

The line diff markup and styles move from `BookingHistoryPanel` into `Components/Shared/LineDiffView.razor`, used by both panels.

## Risks / Trade-offs

- Events created before this change have no history entries. The feature is not released yet, so no backfill.
