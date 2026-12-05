# Spec Delta

## MODIFIED Requirements

### Requirement: Delete a resource
An authorized user SHALL delete a resource after confirmation. Deleting SHALL remove its option assignments, booking roles, role schedules and its bookings (see bookings). Options and their values SHALL remain.

#### Scenario: Delete resource
- **GIVEN** "Old printer" uses option "Material"
- **WHEN** an authorized user deletes it and confirms
- **THEN** "Old printer" no longer exists and "Material" still exists

#### Scenario: Delete a booked resource
- **GIVEN** "Old printer" has two bookings
- **WHEN** an authorized user deletes it and confirms
- **THEN** both bookings no longer exist
