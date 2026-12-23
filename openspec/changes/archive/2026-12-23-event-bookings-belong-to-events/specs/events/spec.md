## MODIFIED Requirements

### Requirement: Responsible user
The responsible user SHALL be an active account. It SHALL default to the creating user. Changing the responsible user SHALL NOT change the event's bookings.

#### Scenario: Deactivated account
- **GIVEN** the account "ben" is deactivated
- **WHEN** an event is saved with responsible "ben"
- **THEN** the save is rejected with a message at the responsible user

### Requirement: Used resources are bookings
For each used instance the system SHALL keep a booking of that resource for the event, without a user, made by the acting user, with the event period (see bookings, "Bookings of events"). Used resources SHALL count as usage like other bookings. Saving SHALL be rejected if the responsible user may not book a used resource for the event period (see bookings, "Bookings of events").

#### Scenario: Two of four printers used
- **GIVEN** "Prusa MK4" with 4 instances
- **WHEN** an event using 2 instances Monday 14:00–17:00 with responsible "assistant" is saved
- **THEN** two bookings of "Prusa MK4" Monday 14:00–17:00 exist, each showing the event and no user

### Requirement: Events of deleted resources and accounts
Deleting a resource SHALL remove it from all events, recorded as "event changed"; the events SHALL remain. Deleting an account SHALL keep events it is responsible for or created, and their bookings, regardless of "delete owned data"; the events SHALL show "deleted user". The event history SHALL show "deleted user" for that account as responsible user and keep no name of it.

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

