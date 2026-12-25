## Why

A full event rejects registrations with "no places left". A place freed by a cancellation goes to whoever looks at the event next, users cannot signal interest, and staff cannot see demand beyond the places (issue #183).

## What Changes

- A user who may register for a full event joins its waiting list instead, answering the same questions. The list is ordered by time of joining; the user sees their position and can leave it.
- When a place becomes free before the start (own cancellation, removal, more places, no limit, deleted account), the first waiting users get the free places automatically and receive an email. Places are still never exceeded.
- When an event is moved, waiting users get the same email with old and new period as participants.
- Waiting-list entries end when the event starts, registration is turned off or the event is cancelled; the users receive an email. Deleting an event deletes them.
- Holders of "Manage events" see the waiting list next to the participant list and remove entries with an optional reason.
- Everyone who may view a full event sees how many users are waiting. The events overview and "Events" on `/bookings` show own waiting-list entries with position.
- Event log: "waiting list joined", "waiting list left" (left, removed, ended); a promotion is logged as "registration created" from the waiting list.
- Deleted accounts and data cleanup delete waiting-list entries.

Out of scope: a per-event switch to turn the waiting list off, a maximum length, manual registration out of order, waiting-list entries in the event history and on the home page agenda.

## Capabilities

### New Capabilities

- `event-waiting-list`: joining, leaving, order, promotion to free places, end of entries, removal by managers, emails, event log entries and deletion of entries.

### Modified Capabilities

- `event-registration`: "Viewing an event" includes users who are or were on the waiting list.
- `event-registration-ui`: "Events overview for participants", "Event page", "Participant list" and "Registrations in my bookings" show the waiting list; new requirement "Waiting list on the event page".
- `event-management-ui`: "Event list" shows the number of waiting users.

## Impact

- Data model: waiting-list entries are registrations with two new status values; the status column is text, so no schema migration is expected.
- `EventRegistrationRules`, `EventRegistrationService` (join, leave, promote, remove), `EventService` (places, registration off, cancel), `RegistrationEmailSender`, a background service that ends entries at the start, user deletion and data cleanup.
- Pages: `EventPage`, participant list, events overview, `/bookings`, event list; resx en/de; email types and templates.
- Backups: waiting-list entries are part of the events section (registrations with new status values); no new columns.
- Unit tests, acceptance step bindings, `covered-scenarios.txt`.
- Docs: `docs/features/events.md`, README/`docs/index.md` feature lists, `docs/get-started/privacy.md`.
