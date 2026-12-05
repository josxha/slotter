# Spec Delta

## MODIFIED Requirements

### Requirement: Delete a role from the UI
An authorized user SHALL delete a role other than `Administrator` only after confirming a dialog that states the number of members who lose the role. `Administrator` SHALL offer no delete action. A rejection because resources use the role (booking access, self-booking or role schedule) SHALL be shown with the names of the resources.

#### Scenario: Confirmed deletion
- **WHEN** the user deletes "Student assistant" (3 members) and confirms the dialog stating 3 members
- **THEN** the role disappears from the list and a success message is shown

#### Scenario: Cancelled deletion
- **WHEN** the user deletes "Student assistant" and cancels
- **THEN** the role still exists

#### Scenario: Role in use
- **GIVEN** "Laser cutter" is restricted to role "Laser"
- **WHEN** the user deletes "Laser" and confirms
- **THEN** an error names "Laser cutter" and "Laser" still exists
