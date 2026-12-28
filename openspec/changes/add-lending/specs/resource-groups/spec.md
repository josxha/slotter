# Spec Delta

## MODIFIED Requirements

### Requirement: Group booking defaults
A group SHALL hold these defaults for its resources: price with unit (default 0 per hour), slot length (default 30 minutes), minimum duration (default empty), end rule (default "within opening hours"), cancellation deadline (default 1440 minutes), booking horizon (default empty), buffer before and after (default 0), booking access (default all signed-in users), opening hours and lending (default not lendable, no late fee). The rules of resources apply to each value.

#### Scenario: Defaults of a new group
- **WHEN** an authorized user saves the group "3D printing" with default schedule "Lab" and nothing else
- **THEN** "3D printing" has price 0.00 per hour, slot length 30 minutes, cancellation deadline 1440 minutes, no booking horizon, buffers 0, access for all signed-in users and default schedule "Lab"

#### Scenario: Invalid slot length in a group
- **WHEN** a group is saved with slot length 25 minutes
- **THEN** the save is rejected because 25 does not divide 1440

#### Scenario: Not lendable by default
- **WHEN** an authorized user saves the group "Cameras" with default schedule "Lab" and nothing else
- **THEN** "Cameras" is not lendable and has no late fee
