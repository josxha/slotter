## ADDED Requirements

### Requirement: Instance names in the resource form
The resource form SHALL show one name field per instance while the number of instances is more than one. Raising the number SHALL add instances named with the next free numbers; each instance SHALL be removable individually, which lowers the number. Lowering the number directly SHALL remove instances from the end of the list.

#### Scenario: Add instances
- **GIVEN** "Prusa MK4" has the instances "1" and "Left"
- **WHEN** the user opens `/resources/{id}` for "Prusa MK4" and sets the instances to 4
- **THEN** the instance names "1", "Left", "2" and "3" are shown

#### Scenario: Remove a named instance
- **GIVEN** "Prusa MK4" has the instances "1", "2" and "3"
- **WHEN** the user removes instance "2" and saves
- **THEN** "Prusa MK4" has 2 instances named "1" and "3"

#### Scenario: One instance has no name field
- **WHEN** the user opens `/resources/new`
- **THEN** no instance name field is shown
