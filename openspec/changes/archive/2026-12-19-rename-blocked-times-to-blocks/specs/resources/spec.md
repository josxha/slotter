## MODIFIED Requirements

### Requirement: Delete a resource
An authorized user SHALL delete a resource after confirmation. Deleting SHALL remove its option assignments, booking roles, role schedules, its bookings (see bookings) and its place in blocks (see blocks). Options and their values SHALL remain.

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

### Requirement: Buffer times
A resource SHALL have a buffer before and a buffer after each booking in minutes (0–1440, default 0), on its slot grid. Buffers SHALL apply to bookings of the resource, including bookings of events, and SHALL NOT be checked against opening hours or blocks.

#### Scenario: Buffer not on the slot grid
- **WHEN** a resource with slot length 30 is saved with buffer after 20
- **THEN** the save is rejected with a message at the buffer after
