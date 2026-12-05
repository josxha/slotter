# Spec Delta

## MODIFIED Requirements

### Requirement: Delete a resource from the UI
Deleting a resource SHALL require confirming a dialog that names the resource, the number of its bookings that will be deleted or lose the resource, and that users of upcoming bookings are notified by email.

#### Scenario: Cancel deletion
- **WHEN** the user clicks delete on "Laser cutter" and cancels the dialog
- **THEN** "Laser cutter" still exists

#### Scenario: Dialog names bookings
- **GIVEN** "Laser cutter" has 3 bookings
- **WHEN** the user clicks delete on "Laser cutter"
- **THEN** the dialog states that 3 bookings will be deleted

### Requirement: Resource form
An authorized user SHALL create and edit a resource in one form with all resource data, group, booking access (all or role selection), default schedule, role schedules, end rule, cancellation deadline (empty = users cannot cancel) and assigned options with their "required" flag. Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

#### Scenario: Edit a resource
- **WHEN** the user changes the price of "Laser cutter" to 6.00 and saves
- **THEN** a success message is shown and the list shows 6.00

#### Scenario: Validation error
- **WHEN** the user saves a resource with slot length 25
- **THEN** an error is shown at the slot length and the entered values remain

#### Scenario: Assign an option
- **WHEN** the user assigns "Material" as required to "Prusa MK4" and saves
- **THEN** "Prusa MK4" uses "Material" as required option

#### Scenario: Disable self-cancellation
- **WHEN** the user clears the cancellation deadline of "Laser cutter" and saves
- **THEN** users can no longer cancel their own bookings of "Laser cutter"
