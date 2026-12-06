## Why

Events such as introductions to a machine or workshops have a date, a description, a limited number of places and a responsible person. They use some resources and make others unusable meanwhile. Slotter has no such object. Staff can only book or block each resource separately, without description, places or a link between the entries.

## What Changes

- New entity "event": name, description, start, end, optional number of places, optional fee per participant (charged with registration later), responsible user, used and blocked resources with a number of instances (all or n), status (scheduled or cancelled).
- Start and end are free to the minute; events are not bound to slots or minimum durations.
- Used resources become bookings for the responsible user (one per instance, price 0, linked to the event; the responsible user needs access, self-booking and open hours, but not slots or minimum duration; no booking emails; changed and cancelled only through the event). They count as usage.
- Blocked resources become blocked times with the event name as reason. They do not count as usage.
- Conflicting bookings are listed to keep or cancel when the event is saved, as for blocked times.
- Saving an event is rejected if its resources do not have enough instances left because of blocked times or other events.
- Cancel an event with a required reason: its bookings are cancelled and its blocked times removed, the event stays listed as cancelled. Delete cancelled or ended events.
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
- `bookings`: bookings of events (one resource, price 0, checked for instances, access, self-booking and opening hours of the responsible user, managed through the event).
- `booking-emails`: no booking emails for bookings of events.
- `booking-ui`: booking lists and details show the event and offer no cancel or edit for its bookings.

## Impact

- New `Slotter/Events` (entity, service, emails), EF Core migration (events table, nullable event reference on blocked times and bookings), `BlockedTimeService` and `BookingService` guards and email suppression, booking pages.
- New pages under `Components/Pages/Events`, `AdminNavGroup`, `Permissions`, `EmailTypes`, `EventTypes`, resx en/de.
- Docs: `docs/features/events.md`, `docs/features/blocked-times.md`, `docs/features/roles.md` (permission), `docs/features/index.md`, `docs/index.md` card, README feature list, `zensical.toml`.
- Interface for a later change "register for events": places, status, description and the cancellation are defined here; registration, participant list, attendance, role granted after attendance, registration questions, refresh date and emails to participants are out of scope.
- Also out of scope: recurring events and event templates, public event list and dashboard, events in the booking calendar beyond their blocked times.
