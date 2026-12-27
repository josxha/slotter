## 1. Service

- [ ] 1.1 Reject a changed start or end of a stored event in `EventService.SaveAsync` with a new problem code and the message from the spec (en, de)
- [ ] 1.2 Limit the start-in-the-past check to new events
- [ ] 1.3 Remove rescheduling and the moved email: `RescheduleAsync`, `SendMovedAsync`, waiting-list notification, `EmailTypes.EventMoved`, its resx keys and placeholder entry
- [ ] 1.4 Migration deleting stored `EventMoved` templates; backup restore skips unknown template types
- [ ] 1.5 Unit tests: changed start, changed end, running event changed without period change, no reminder/email side effects

## 2. UI

- [ ] 2.1 `EventFormFields`: read-only start and end with hint on `/events/{id}/edit`; duration keeping only on the new-event form
- [ ] 2.2 bUnit test for the edit form

## 3. Acceptance tests

- [ ] 3.1 Rebind changed scenarios (events "Move an event", "Change the end", "Running event changed", "Event moved"; event-history "Event renamed"; bookings and event-registration "Event moved"; event-management-ui "Edit form") and update `covered-scenarios.txt`, removing the waiting-list scenario

## 4. Docs

- [ ] 4.1 `docs/features/events.md`: date is fixed after creation, cancel and copy for a new date
