## ADDED Requirements

### Requirement: Buffers in the grid
The calendar SHALL mark the buffers before and after each booking in the row of the booking, distinguishable from bookings and free time. Slots that a booking of the viewer would only reach through a buffer SHALL NOT be free, unless the viewer holds "Ignore buffer times".

#### Scenario: Buffer after a booking
- **GIVEN** "Laser cutter" with 1 instance, buffer after 30, is booked Monday 13:00–14:00
- **WHEN** "jdoe" opens Monday
- **THEN** the row "Laser cutter" marks 14:00–14:30 as buffer
- **AND** the slot 14:00 is not free
