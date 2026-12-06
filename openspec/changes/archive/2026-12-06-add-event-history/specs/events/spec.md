## ADDED Requirements

### Requirement: Event history
Each event SHALL keep an entry per event: created, changed or cancelled. Deleting a resource SHALL add a changed entry with field resources to every event that lists it, also cancelled and ended ones. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (name, interval, places, fee, responsible user, resources with mode and instances, description). A cancelled entry SHALL store the reason. A save that changes no field SHALL NOT add an entry.

#### Scenario: Event moved
- **GIVEN** the event "Laser cutter introduction" Monday 09:45–11:15 created by "assistant"
- **WHEN** "admin" moves it to Tuesday 09:45–11:15
- **THEN** the event has a history entry "changed" by "admin" with field interval, old value Monday 09:45–11:15 and new value Tuesday 09:45–11:15, after the entry "created" by "assistant"

#### Scenario: Event cancelled
- **WHEN** "assistant" cancels the event with reason "Trainer ill"
- **THEN** the event has a history entry "cancelled" by "assistant" with reason "Trainer ill"

#### Scenario: Resource deleted
- **GIVEN** the event uses "Laser cutter" and blocks "Prusa MK4"
- **WHEN** "admin" deletes "Prusa MK4"
- **THEN** the event has a history entry "changed" by "admin" with field resources, old value both resources and new value "Laser cutter"

#### Scenario: Saved without changes
- **WHEN** the user saves the event form without changing a field
- **THEN** no history entry is added

### Requirement: Event history retention and access
History entries SHALL NOT be edited or deleted except together with the event. When the acting user's account is deleted, the entry SHALL remain without user. Only users with "Manage events" SHALL read the history.

#### Scenario: Actor deleted
- **GIVEN** the event has a history entry "changed" by "admin"
- **WHEN** the account "admin" is deleted
- **THEN** the entry remains without user

#### Scenario: Without permission
- **WHEN** a user without "Manage events" requests the history of an event
- **THEN** nothing is returned
