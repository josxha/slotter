## MODIFIED Requirements

### Requirement: Bookings and blocked times in the grid
Each row SHALL show the uncancelled bookings and the blocked times of the resource that overlap the day, each from start to end. Blocked times SHALL show "Blocked" and their reason.

#### Scenario: Cancelled booking
- **GIVEN** a cancelled booking of "Laser cutter" Monday 13:00–14:00
- **WHEN** the user opens Monday
- **THEN** no booking is shown for "Laser cutter" 13:00–14:00

#### Scenario: Blocked time
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order"
- **WHEN** the user opens Monday
- **THEN** the row "Laser cutter" shows "Blocked: Out of order"
