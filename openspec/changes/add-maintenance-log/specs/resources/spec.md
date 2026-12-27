## MODIFIED Requirements

### Requirement: Delete a resource
An authorized user SHALL delete a resource after confirmation. Deleting SHALL remove its option assignments, booking roles, role schedules, its bookings (see bookings), its place in blocks (see blocks) and its maintenance log (see maintenance-log). Options and their values SHALL remain.

#### Scenario: Delete resource
- **GIVEN** "Old printer" uses option "Material"
- **WHEN** an authorized user deletes it and confirms
- **THEN** "Old printer" no longer exists and "Material" still exists

#### Scenario: Delete a booked resource
- **GIVEN** "Old printer" has two bookings
- **WHEN** an authorized user deletes it and confirms
- **THEN** both bookings no longer exist

#### Scenario: Delete a blocked resource
- **GIVEN** a block for "Old printer" and "Laser cutter"
- **WHEN** "Old printer" is deleted
- **THEN** the block remains for "Laser cutter" only

#### Scenario: Delete a maintained resource
- **GIVEN** "Old printer" has two maintenance entries
- **WHEN** an authorized user deletes it and confirms
- **THEN** both maintenance entries no longer exist

## ADDED Requirements

### Requirement: Instance names
Each instance of a resource with more than one instance SHALL have a name: required, at most 50 characters after trimming, unique case-insensitively within the resource. A resource with one instance SHALL have no instance name. Instance names SHALL NOT assign bookings, blocks or events to an instance; these keep counting instances.

#### Scenario: Name instances
- **WHEN** an authorized user saves "Prusa MK4" with the instances "Left" and "Right"
- **THEN** "Prusa MK4" has 2 instances named "Left" and "Right"

#### Scenario: Duplicate instance name
- **WHEN** an authorized user saves "Prusa MK4" with the instances "Left" and " left "
- **THEN** the save is rejected with a message at the second instance name

#### Scenario: Same instance name in two resources
- **GIVEN** "Prusa MK4" has an instance "1"
- **WHEN** an authorized user saves "Bambu X1" with the instances "1" and "2"
- **THEN** the save succeeds

#### Scenario: Back to one instance
- **GIVEN** "Prusa MK4" has the instances "Left" and "Right"
- **WHEN** an authorized user removes "Right" and saves
- **THEN** "Prusa MK4" has 1 instance without a name

### Requirement: Instance names of existing resources
On upgrade, each existing resource with n > 1 instances SHALL get the instance names "1" to "n".

#### Scenario: Upgrade
- **GIVEN** before the upgrade "Prusa MK4" has 3 instances
- **WHEN** Slotter is upgraded
- **THEN** "Prusa MK4" has the instances "1", "2" and "3"
