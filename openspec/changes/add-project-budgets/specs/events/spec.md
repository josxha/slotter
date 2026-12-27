## ADDED Requirements

### Requirement: Event project
An event SHALL have an optional project (see projects, "Events on a project").

#### Scenario: Event saved with a project
- **GIVEN** "assistant" is a member of "Drone prototype"
- **WHEN** an event with responsible "assistant" is saved on "Drone prototype"
- **THEN** the event is on "Drone prototype"

## MODIFIED Requirements

### Requirement: Event history
Each event SHALL keep a history entry when it is created, changed or cancelled. Deleting a resource SHALL add a changed entry to every event listing it, also to cancelled and ended ones. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (name, places, fee, project, responsible user, resources, description, registration settings, questions). A cancelled entry SHALL store the reason. A save that changes no field SHALL NOT add an entry.

#### Scenario: Event renamed
- **GIVEN** the event "Laser cutter introduction" created by "assistant"
- **WHEN** "admin" renames it to "Laser cutter basics"
- **THEN** the event has a history entry "changed" by "admin" with field name, old value "Laser cutter introduction" and new value "Laser cutter basics", after the entry "created" by "assistant"

#### Scenario: Event moved
- **GIVEN** the event "Laser cutter introduction" Monday 09:45–11:15
- **WHEN** "admin" tries to move it to Tuesday 09:45–11:15
- **THEN** no history entry is added

#### Scenario: Event cancelled
- **WHEN** "assistant" cancels the event with reason "Trainer ill"
- **THEN** the event has a history entry "cancelled" by "assistant" with reason "Trainer ill"

#### Scenario: Resource deleted
- **GIVEN** the event uses "Laser cutter" and blocks "Prusa MK4"
- **WHEN** "admin" deletes "Prusa MK4"
- **THEN** the event has a history entry "changed" by "admin" with field resources, old value both resources and new value "Laser cutter"

#### Scenario: Question added
- **WHEN** "assistant" adds the required checkbox question "I passed the online quiz"
- **THEN** the event has a history entry "changed" with field questions and the new line "I passed the online quiz (checkbox, required)"

#### Scenario: Project changed
- **GIVEN** the event is on "Drone prototype"
- **WHEN** "admin" removes the project
- **THEN** the event has a history entry "changed" by "admin" with field project, old value "Drone prototype" and no new value

#### Scenario: Saved without changes
- **WHEN** the user saves the event form without changing a field
- **THEN** no history entry is added
