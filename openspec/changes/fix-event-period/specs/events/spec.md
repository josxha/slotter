## MODIFIED Requirements

### Requirement: No start in the past
The start of an event SHALL NOT lie in the past when the event is created.

#### Scenario: Start in the past
- **GIVEN** it is Monday 10:00
- **WHEN** an event is saved from Monday 09:30 to Monday 12:00
- **THEN** the save is rejected with a message at the start

#### Scenario: Running event changed
- **GIVEN** it is Monday 10:00 and an event runs Monday 09:00–12:00
- **WHEN** its places are changed to 12
- **THEN** the change is saved

### Requirement: Change an event
An authorized user SHALL change every field of a scheduled event except start and end until its end. A change of start or end SHALL be rejected with "the date of an event cannot be changed; cancel it and create a new one". A change SHALL be checked like a new event, excluding the event itself, and SHALL list only the bookings that conflict because of it. A change SHALL be saved only if the event was not changed or cancelled since the user opened it.

#### Scenario: Move an event
- **GIVEN** an event Monday 09:45–11:15 for "Laser cutter"
- **WHEN** an authorized user tries to move it to Tuesday 09:45–11:15
- **THEN** the change is rejected with "the date of an event cannot be changed; cancel it and create a new one"

#### Scenario: Change the end
- **GIVEN** an event Monday 09:45–11:15
- **WHEN** an authorized user tries to change its end to 12:00
- **THEN** the change is rejected with "the date of an event cannot be changed; cancel it and create a new one"

#### Scenario: Ended event
- **GIVEN** an event that ended yesterday
- **WHEN** an authorized user tries to change it
- **THEN** the change is rejected with "ended events cannot be changed"

#### Scenario: Changed in the meantime
- **GIVEN** two authorized users open the same event
- **WHEN** both save a change one after the other
- **THEN** the second change is rejected with "changed in the meantime"

### Requirement: Event history
Each event SHALL keep a history entry when it is created, changed or cancelled. Deleting a resource SHALL add a changed entry to every event listing it, also to cancelled and ended ones. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (name, places, fee, responsible user, resources, description, registration settings, questions). A cancelled entry SHALL store the reason. A save that changes no field SHALL NOT add an entry.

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

#### Scenario: Saved without changes
- **WHEN** the user saves the event form without changing a field
- **THEN** no history entry is added
