## Why

Events such as workshops often only take place with a minimum number of participants. Staff check registrations shortly before the start and cancel by hand; this is easy to forget, and a late cancellation leaves participants and the responsible user too little time to plan (issue #191).

## What Changes

- An event with registration on gets an optional minimum number of participants (at most the places) and a deadline: an amount of minutes, hours or days before the start.
- When the deadline is reached and a scheduled event has fewer registered participants than the minimum, it is cancelled automatically like a manual cancellation: bookings cancelled, blocks removed, registrations cancelled, waiting-list entries ended, participants and the responsible user notified.
- The reason is "Minimum number of participants not reached", shown in each reader's language. History and event log show the cancellation as automatic, without an acting user.
- When the minimum is reached by the deadline, nothing happens; later cancellations of registrations do not trigger a cancellation.
- Users who may view the event see the minimum and the deadline on the event page until the deadline.
- Event templates and copies carry minimum and deadline like the other registration settings.

Out of scope: an automatic reminder to staff before the deadline, extending the deadline automatically, minimums for events without registration.

## Capabilities

### New Capabilities

- `event-minimum-participants`: minimum and deadline settings, their checks, the automatic cancellation and how it appears in history, event log and emails.

### Modified Capabilities

- `event-registration-ui`: new requirements "Minimum participants in the event form" and "Minimum participants on the event page".
- `event-management-ui`: "Cancellation in the history" shows automatic cancellations.
- `event-templates`: "Event template data" includes minimum and deadline.

## Impact

- Data model: two nullable columns on events and event templates (minimum, deadline lead time with unit), a marker for automatic cancellation; EF Core migration.
- `EventService` (checks, automatic cancel), `EventRegistrationService.ProcessAsync` / `WaitingListService` (per-minute run), `EventTemplateService`, `EventHistory`, `EventLogEntries`, cancellation emails (localized reason).
- Pages: event form (registration settings), event page, history; resx en/de.
- Backups: new columns in the events and event templates sections.
- Unit tests, acceptance step bindings, `covered-scenarios.txt`.
- Docs: `docs/features/events.md`.
