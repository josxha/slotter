# Proposal

## Why

Moving an event changes the date for registered participants and waiting users without their consent; they only get an email. A new date must be chosen by the participants themselves, so staff cancel the event and create a new one instead of moving it (#207).

## What Changes

- **BREAKING** Start and end of an existing event can no longer be changed, also not the end of a running event. Every other field stays changeable until the event ends.
- The edit form shows start and end without letting them be changed, with a hint to cancel the event and create a new one (e.g. with "Copy").
- The email to participants and waiting users about a changed period is removed, and with it its email template.
- Reminders no longer need to be scheduled again after a move.
- Event bookings and blocks keep the period of their event for their whole life.

## Capabilities

### New Capabilities

_None._

### Modified Capabilities

- `events`: "No start in the past" only applies on creation; "Change an event" excludes start and end; history no longer has the field interval.
- `event-management-ui`: edit form shows the period read-only with a hint; "Keep the duration" applies when creating and copying.
- `event-registration`: no email when the period changes; reminders are not rescheduled.
- `event-waiting-list`: requirement "Waiting users and moved events" removed.
- `bookings`: event bookings no longer move with the event.

## Impact

- `EventService` (change rejects a different period), `EventEdit.razor`, `RegistrationEmailSender`, `EventRegistrationService` (reminder rescheduling, waiting-list notification).
- Email type `EventMoved` with its resx keys and stored custom templates removed.
- Docs: `docs/features/events.md`.
- Acceptance tests and unit tests that move events are removed or rewritten.
- Open change `add-project-budgets` (PR 205) also modifies "Event history" in `events`; the change archived second rebases its delta.
