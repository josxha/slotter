## MODIFIED Requirements

### Requirement: Compact rows for instances
Bookings of a resource SHALL be placed on as few rows as possible, so that overlapping bookings use different rows (see "Blocked instances in rows"). A resource with one instance SHALL have one row. A resource with several instances SHALL get one more free row "{name} ({n}×)", n being the instances not used by any entry that day, or "{name}" if n is 0, unless blocked times block all instances at one moment that day. Rows SHALL NOT represent specific instances.

#### Scenario: Four laser cutters, two bookings at once
- **GIVEN** "LS200" with 4 instances is booked Monday 13:00–14:00 and 13:30–15:00
- **WHEN** the user opens Monday
- **THEN** "LS200" has 2 rows with one booking each and a free row "LS200 (2×)"

#### Scenario: Adjacent bookings share a row
- **GIVEN** "LS200" with 4 instances is booked Monday 13:00–14:00 and 14:00–15:00
- **WHEN** the user opens Monday
- **THEN** both bookings are in one row and the free row is "LS200 (3×)"

#### Scenario: No bookings
- **GIVEN** "LS200" with 4 instances has no booking on Monday
- **WHEN** the user opens Monday
- **THEN** "LS200" has only the free row "LS200 (4×)"

#### Scenario: All instances used at one moment
- **GIVEN** "Prusa MK4" with 2 instances is booked Monday 13:00–14:00 twice
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows with one booking each and a free row "Prusa MK4" whose slots 13:00–14:00 are not free

#### Scenario: Partial block
- **GIVEN** "Prusa MK4" with 2 instances has 1 instance blocked Monday 08:00–18:00
- **WHEN** the user opens Monday
- **THEN** one row shows the blocked time and the free row is "Prusa MK4 (1×)"

#### Scenario: All instances blocked
- **GIVEN** "Prusa MK4" with 2 instances has both instances blocked all Monday
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows with the blocked time and no free row

#### Scenario: All instances blocked for some hours
- **GIVEN** "Prusa MK4" with 2 instances has both instances blocked Monday 08:00–10:00 and is open until 18:00
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows without free row, and the slots from 10:00 are selectable in both rows

#### Scenario: Two blocked times together
- **GIVEN** "Prusa MK4" with 2 instances has 1 instance blocked Monday 08:00–12:00 and 1 instance blocked 10:00–14:00
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows with the blocked times and no free row

#### Scenario: One instance
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 13:00–14:00
- **WHEN** the user opens Monday
- **THEN** "Laser cutter" has one row with the booking and free slots before and after it

### Requirement: Blocked instances in rows
Each blocked instance SHALL be shown on a row that has no booking at that time, on a new row while the resource has fewer rows than instances, else on top of the row with the fewest blocked entries at that time. Blocked times SHALL NOT raise the number of rows above the number of instances; a booking kept during a blocked time SHALL be shown on top of the blocked bar.

#### Scenario: Booking kept during a full block
- **GIVEN** "Prusa MK4" with 5 instances has all instances blocked Monday 08:00–18:00 and a booking 13:00–14:00 was kept
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 5 rows with the blocked time, the booking is shown on top of one of them, and there is no free row
