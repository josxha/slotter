## Why

Organizers and administrators need to see who changed an event and what changed, on the event itself. The event log records these changes, but only as one-line summaries mixed with all other log entries.

## What Changes

- Each event keeps a history: created, changed (with old and new value per field), cancelled (with reason) and resource removed by deleting a resource.
- The event page shows the history like the booking history: newest first, with a line diff per changed field.
- The event log entries stay as they are.

## Capabilities

### Modified Capabilities

- `events`: event history.
- `event-management-ui`: history on the event page.

## Impact

- New table `EventChanges` (migration `AddEventHistory`), deleted with the event; the actor is cleared when the account is deleted.
- `EventService` writes entries in the same transaction as the change and gains `GetHistoryAsync`.
- `EventEdit.razor` shows a new `EventHistoryPanel`; the line diff styles move to a shared component.
- Docs: `docs/features/events.md`.
