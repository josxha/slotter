## MODIFIED Requirements

### Requirement: Event log entries for events
The system SHALL record "event created", "event changed", "event cancelled" and "event deleted" with the acting user, the event name, the period and the resource names. Changes SHALL list the old and new values of changed fields; for the description and the responsible user only the field name. Cancellations SHALL include the reason.

#### Scenario: Log a cancellation
- **WHEN** "assistant" cancels "Laser cutter introduction" with reason "Trainer ill"
- **THEN** the event log contains "event cancelled" naming "assistant", "Laser cutter introduction" and "Trainer ill"

#### Scenario: Log a new responsible user
- **WHEN** "admin" changes the responsible user from "assistant" to "jdoe"
- **THEN** the event log contains "event changed" listing "Responsible" without the user names

### Requirement: Events of deleted resources and accounts
Deleting a resource SHALL remove it from all events, recorded as "event changed"; the events SHALL remain. Deleting an account SHALL keep events it is responsible for or created, and their bookings, regardless of "delete owned data"; they SHALL show "deleted user". The event history SHALL show "deleted user" for that account as responsible user and keep no name of it.

#### Scenario: Resource deleted
- **GIVEN** an event for "Old printer" and "Laser cutter"
- **WHEN** "Old printer" is deleted
- **THEN** the event remains with "Laser cutter" only

#### Scenario: Responsible account deleted
- **GIVEN** "ben" is responsible for an event
- **WHEN** the account "ben" is deleted
- **THEN** the event remains and shows "deleted user" as responsible

#### Scenario: Responsible user in history
- **GIVEN** the history of an event has a change of the responsible user from "ben" to "jdoe"
- **WHEN** the account "ben" is deleted
- **THEN** the history entry shows the change from "deleted user" to "jdoe"
