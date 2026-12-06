## Why

Events have places and an optional fee, but nobody can sign up. Participants of an introduction today book a separate entry per person, without a link to the event, without a participant list and without a way to tell them about a cancellation. Organizers learn about sign-ups only by looking at the calendar, and granting machine access after an introduction is a manual role assignment.

## What Changes

- Events get registration settings: registration on or off (default off), who may register (all signed-in users or holders of selected roles), an optional role granted on completion, and registration questions (text, checkbox, select; required or not; optional link).
- Signed-in users see the events they may register for in `/events` (filter by period and search text) and register on the event page `/events/{id}` with the button "Register". Registering needs no "book resources" permission.
- Places limit the active registrations; one registration per user and event; registration and own cancellation until the start.
- A registration stores the answers, the fee at the time of registration and the language. It is not a booking: the event's used resources stay the only bookings and count as usage.
- Emails: confirmation to the participant, notice to the responsible user on each registration and own cancellation, reminder to the participant (same lead time as bookings), emails to participants when the event is moved, when they are removed and when the event is cancelled (with reason).
- Holders of "Manage events" see the participant list with answers, remove participants, mark fees as paid and mark participants as completed after the start; completing adds the completion role.
- The event form moves to `/events/{id}/edit`; `/events/{id}` becomes the event page for participants and managers. Calendar entries of an event open the event page for everyone who may view the event.
- "My bookings" lists the user's upcoming registrations.
- Event log entries for registrations, cancellations, removals and completions.

Out of scope: waiting list, registering other users, refresher dates of introductions, online payment.

## Capabilities

### New Capabilities

- `event-registration`: registration settings, who may register, places, questions, registration data, own cancellation, removal, effects of event changes and cancellation, completion with role, payment mark, emails, event log entries, deleted accounts.
- `event-registration-ui`: events overview for participants, event page with register and cancel, participant list, registration settings in the event form, registrations in "My bookings".

### Modified Capabilities

- `event-management-ui`: access to `/events` and `/events/{id}` for all signed-in users, form at `/events/{id}/edit`, navigation entry for all signed-in users, copy includes registration settings.
- `events`: history covers the registration settings.
- `booking-calendar`: event entries open the event page for every viewer who may view the event.
- `booking-ui`: "My bookings" also lists registrations.

## Impact

- New tables for registrations, questions and registration roles; new columns on `Events`; migration.
- `EventService` and new `EventRegistrationService`; reminder service extended to registrations.
- New email types and resx strings (en, de); new event log types.
- Docs: `docs/features/events.md`, `bookings.md`, `calendar.md`, `docs/features/index.md`, README.
