## ADDED Requirements

### Requirement: Event project
An event SHALL have an optional project (see projects, "Events on a project").

#### Scenario: Event saved with a project
- **GIVEN** "assistant" is a member of "Drone prototype"
- **WHEN** an event with responsible "assistant" is saved on "Drone prototype"
- **THEN** the event is on "Drone prototype"
