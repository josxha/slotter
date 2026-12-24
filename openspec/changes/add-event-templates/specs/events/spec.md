## MODIFIED Requirements

### Requirement: Change an event
An authorized user SHALL change every field of a scheduled event until its end, except fields fixed by a template (see event-templates, "Fixed fields"). A change SHALL be checked like a new event, excluding the event itself, and SHALL list only the bookings that conflict because of it. A change SHALL be saved only if the event was not changed or cancelled since the user opened it.

#### Scenario: Move an event
- **GIVEN** an event Monday 09:45–11:15 for "Laser cutter"
- **WHEN** an authorized user moves it to Tuesday 09:45–11:15
- **THEN** "Laser cutter" is free on Monday 09:45–11:15 and occupied on Tuesday

#### Scenario: Ended event
- **GIVEN** an event that ended yesterday
- **WHEN** an authorized user tries to change it
- **THEN** the change is rejected with "ended events cannot be changed"

#### Scenario: Changed in the meantime
- **GIVEN** two authorized users open the same event
- **WHEN** both save a change one after the other
- **THEN** the second change is rejected with "changed in the meantime"
