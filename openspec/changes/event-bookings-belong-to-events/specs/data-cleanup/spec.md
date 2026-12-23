## MODIFIED Requirements

### Requirement: Past events
The events section SHALL affect events whose period ended before the cutoff, scheduled or cancelled. Mode "anonymize" SHALL remove the user, answers, cancellation reason and all acting users from their registrations (status, fee, payment and completion marks stay) and anonymize their bookings as in the bookings section. Name, description and cancellation reason of the event SHALL stay. Mode "delete" SHALL delete the events with their registrations, history, bookings and blocks.

#### Scenario: Anonymize registrations
- **GIVEN** an event that ended two years ago with a completed registration of "jdoe"
- **WHEN** events before one year ago are anonymized
- **THEN** the event shows one completed registration of "deleted user" without answers

#### Scenario: Anonymize event bookings
- **GIVEN** an event that ended two years ago uses "Laser cutter" with responsible "assistant"
- **WHEN** events before one year ago are anonymized
- **THEN** the event's booking of "Laser cutter" remains without booking user and history

