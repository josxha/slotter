## MODIFIED Requirements

### Requirement: Delete a resource from the UI
Deleting a resource SHALL require confirming a dialog that names the resource, the number of its bookings that will be deleted or lose the resource, the number of its maintenance entries that will be deleted, and that users of upcoming bookings are notified by email.

#### Scenario: Cancel deletion
- **WHEN** the user clicks delete on "Laser cutter" and cancels the dialog
- **THEN** "Laser cutter" still exists

#### Scenario: Dialog names bookings
- **GIVEN** "Laser cutter" has 3 bookings
- **WHEN** the user clicks delete on "Laser cutter"
- **THEN** the dialog states that 3 bookings will be deleted

#### Scenario: Dialog names maintenance entries
- **GIVEN** "Laser cutter" has 2 maintenance entries
- **WHEN** the user clicks delete on "Laser cutter"
- **THEN** the dialog states that 2 maintenance entries will be deleted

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
