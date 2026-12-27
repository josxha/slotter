## 1. Service

- [x] 1.1 Reject a changed start or end of a stored event in `EventService.SaveAsync` with a new problem code and the message from the spec (en, de)
- [x] 1.2 Limit the start-in-the-past check to new events
- [x] 1.3 Remove rescheduling and the moved email: `RescheduleAsync`, `SendMovedAsync`, waiting-list notification, `EmailTypes.EventMoved`, its resx keys and placeholder entry
- [x] 1.4 Migration deleting stored `EventMoved` templates, with a test in `DatabaseMigrationTests`
- [x] 1.5 Unit tests: changed start, changed end, running event changed without period change, no reminder/email side effects

## 2. UI

- [x] 2.1 `EventEdit.razor`: read-only start and end pickers with hint on `/events/{id}/edit`
- [x] 2.2 bUnit test for the edit form

## 3. Acceptance tests

- [x] 3.1 Rebind changed scenarios (events "Move an event", "Change the end", "Running event changed", "Event moved"; event-history "Event renamed"; bookings and event-registration "Event moved"; event-management-ui "Edit form") and update `covered-scenarios.txt`, removing the waiting-list scenario

## 4. Docs

- [x] 4.1 `docs/features/events.md`: date is fixed after creation, cancel and copy for a new date
