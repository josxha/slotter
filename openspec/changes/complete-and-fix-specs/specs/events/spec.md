## MODIFIED Requirements

### Requirement: Event history
Each event SHALL keep a history entry when it is created, changed or cancelled. Deleting a resource SHALL add a changed entry to every event listing it, also to cancelled and ended ones. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (name, interval, places, fee, responsible user, resources, description, registration settings, questions). A cancelled entry SHALL store the reason. A save that changes no field SHALL NOT add an entry.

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

#### Scenario: Question added
- **WHEN** "assistant" adds the required checkbox question "I passed the online quiz"
- **THEN** the event has a history entry "changed" with field questions and the new line "I passed the online quiz (checkbox, required)"

#### Scenario: Saved without changes
- **WHEN** the user saves the event form without changing a field
- **THEN** no history entry is added

