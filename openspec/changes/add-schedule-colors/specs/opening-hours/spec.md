## ADDED Requirements

### Requirement: Schedule colour
A schedule SHALL have an optional colour from the fixed set green, blue, yellow, orange, red, purple, teal and grey. Without a colour the schedule is not highlighted in the calendar.

#### Scenario: Save a colour
- **WHEN** an authorized user saves "Lab" with colour green
- **THEN** "Lab" has colour green

#### Scenario: No colour
- **WHEN** an authorized user saves "Building" without a colour
- **THEN** "Building" has no colour
