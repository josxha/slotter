## MODIFIED Requirements

### Requirement: Recording does not affect operations
Failure to store an event SHALL NOT make the triggering operation fail. The failure SHALL be written to the technical log.

#### Scenario: Database write fails
- **GIVEN** the event cannot be stored
- **WHEN** a role is created
- **THEN** the role is created and the technical log contains an error about the lost event

