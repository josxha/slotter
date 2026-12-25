## MODIFIED Requirements

### Requirement: Viewing an event
A signed-in user SHALL view an event if they hold "Manage events", are responsible for it, are or were registered or on its waiting list, or may register for it apart from places and start. Everyone who may view the event SHALL see the number of free places; only holders of "Manage events" SHALL see who is registered. Others SHALL get "not found".

#### Scenario: Not allowed to register
- **GIVEN** "Advanced 3D printing" is restricted to "3D printing basics" and "jdoe" neither holds it nor is registered
- **WHEN** "jdoe" opens the event
- **THEN** "not found" is shown

#### Scenario: Responsible user
- **GIVEN** "assistant" is responsible for "Staff meeting", which has registration off, and does not hold "Manage events"
- **WHEN** "assistant" opens the event
- **THEN** the event is shown

#### Scenario: Former waiting user
- **GIVEN** "jdoe" was on the waiting list of "Advanced 3D printing" and no longer holds "3D printing basics"
- **WHEN** "jdoe" opens the event
- **THEN** the event is shown
