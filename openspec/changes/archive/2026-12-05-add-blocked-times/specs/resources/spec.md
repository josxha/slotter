## MODIFIED Requirements

### Requirement: Delete a resource
An authorized user SHALL delete a resource after confirmation. Deleting SHALL remove its option assignments, booking roles, role schedules, its bookings (see bookings) and its place in blocked times (see blocked-times). Options and their values SHALL remain.

#### Scenario: Delete resource
- **GIVEN** "Old printer" uses option "Material"
- **WHEN** an authorized user deletes it and confirms
- **THEN** "Old printer" no longer exists and "Material" still exists

#### Scenario: Delete a booked resource
- **GIVEN** "Old printer" has two bookings
- **WHEN** an authorized user deletes it and confirms
- **THEN** both bookings no longer exist

#### Scenario: Delete a blocked resource
- **GIVEN** a blocked time for "Old printer" and "Laser cutter"
- **WHEN** "Old printer" is deleted
- **THEN** the blocked time remains for "Laser cutter" only
