## MODIFIED Requirements

### Requirement: Event template data
An event template SHALL have the data of an event (see events, "Event data", "Used and blocked resources"; event-registration, "Registration settings", "Registration questions"; event-minimum-participants, "Minimum participants setting") with the same limits, except start, end and responsible user: a duration instead of start and end (1 minute to 365 days) and no responsible user. Template names SHALL NOT be unique.

#### Scenario: Save an introduction template
- **WHEN** an authorized user saves the template "Laser cutter introduction" with duration 90 minutes, 5 places, using "Laser cutter", registration for all signed-in users and the required checkbox question "I passed the online quiz"
- **THEN** the template exists with these values

#### Scenario: Missing duration
- **WHEN** a template is saved with duration 0 minutes
- **THEN** the save is rejected with a message at the duration

#### Scenario: Template with a minimum
- **WHEN** an authorized user saves the template "3D printing workshop" with registration on, 10 places, minimum 4 and deadline 2 days
- **THEN** the template exists with minimum 4 and deadline 2 days
