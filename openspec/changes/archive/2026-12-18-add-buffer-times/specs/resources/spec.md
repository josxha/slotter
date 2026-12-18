## ADDED Requirements

### Requirement: Buffer times
A resource SHALL have a buffer before and a buffer after each booking in minutes (0–1440, default 0), on its slot grid. Buffers SHALL apply to bookings of the resource, including bookings of events, and SHALL NOT be checked against opening hours or blocked times.

#### Scenario: Buffer not on the slot grid
- **WHEN** a resource with slot length 30 is saved with buffer after 20
- **THEN** the save is rejected with a message at the buffer after
