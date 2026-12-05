# Spec Delta

## MODIFIED Requirements

### Requirement: Delete a resource from the UI
Deleting a resource SHALL require confirming a dialog that names the resource and the number of its bookings that will be deleted.

#### Scenario: Cancel deletion
- **WHEN** the user clicks delete on "Laser cutter" and cancels the dialog
- **THEN** "Laser cutter" still exists

#### Scenario: Dialog names bookings
- **GIVEN** "Laser cutter" has 3 bookings
- **WHEN** the user clicks delete on "Laser cutter"
- **THEN** the dialog states that 3 bookings will be deleted
