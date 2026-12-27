## ADDED Requirements

### Requirement: Instance names
Each instance of a resource with more than one instance SHALL have a name: required, at most 50 characters after trimming, unique case-insensitively within the resource. A resource with one instance SHALL have no instance name. Bookings SHALL NOT be assigned to an instance; they count against the resource's number of instances.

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
