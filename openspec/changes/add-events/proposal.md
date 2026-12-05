## Why

Events such as introductions to a machine or workshops have a date, a description, a limited number of places, a responsible person and occupy resources. Slotter has no such object. Staff can only block the resources with a blocked time, which carries a reason but no description, places or responsible person, and cannot be cancelled as a whole.

## What Changes

- New entity "event": name, description, start, end, optional number of places, responsible user, resources with the number of occupied instances, status (scheduled or cancelled).
- Start and end are free to the minute; events are not bound to slots, opening hours or minimum durations.
- An event occupies its resources like a blocked time with the event name as reason: bookings cannot use the occupied instances, the booking page names the event, and conflicting bookings are listed to keep or cancel when the event is saved. Events are not bookings and do not count as usage.
- Saving an event is rejected if its resources do not have enough instances left because of blocked times or other events.
- Cancel an event with a required reason: the resources are free again, the event stays listed as cancelled. Delete cancelled or ended events.
- Email to the responsible user when someone else assigns them or cancels the event.
- New page `/events` with list, filter (period, cancelled), create, copy, edit, cancel, delete. New permission "Manage events".
- The blocked time list shows the blocked times of events read-only with the event name.
- Event log entries for created, changed, cancelled and deleted events.

## Capabilities

### New Capabilities

- `events`: data, resource occupation, availability check, change, cancel, delete, emails, event log entries, deleted resources and accounts.
- `event-management-ui`: permission, navigation entry, list with filters, form with copy, conflict dialog, cancel and delete.

### Modified Capabilities

- `blocked-times`: blocked times of events are changed and deleted only through their event.
- `blocked-time-management-ui`: the list shows blocked times of events read-only; end now and delete are not offered for them.

## Impact

- New `Slotter/Events` (entity, service, emails), EF Core migration (events table, nullable event reference on blocked times), `BlockedTimeService` list and edit guards.
- New pages under `Components/Pages/Events`, `AdminNavGroup`, `Permissions`, `EmailTypes`, `EventTypes`, resx en/de.
- Docs: `docs/features/events.md`, `docs/features/blocked-times.md`, `docs/features/roles.md` (permission), `docs/features/index.md`, `docs/index.md` card, README feature list, `zensical.toml`.
- Interface for a later change "register for events": places, status, description and the cancellation are defined here; registration, participant list, attendance, role granted after attendance, registration questions and emails to participants are out of scope.
- Also out of scope: recurring events and event templates, public event list and dashboard, events in the booking calendar beyond their blocked times.
