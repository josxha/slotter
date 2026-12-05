## ADDED Requirements

### Requirement: Blocked times on the booking page
For each selected resource, and each resource of a selected "any" of a group, the booking page SHALL show the blocked times that overlap the shown month with period ("until further notice" if open) and reason, and the number of blocked instances if not all are blocked. Start times and days SHALL be free only where no blocked time takes the last instance (see bookings).

#### Scenario: Broken machine
- **GIVEN** "Laser cutter" is blocked from Monday 08:00 without end with reason "Out of order"
- **WHEN** "jdoe" selects "Laser cutter"
- **THEN** the page shows "Laser cutter blocked from Monday 08:00 until further notice: Out of order" and no day from Monday on is selectable

#### Scenario: One of two printers blocked
- **GIVEN** "Prusa MK4" with 2 instances has a blocked time with 1 instance Monday 08:00–18:00 with reason "Maintenance"
- **WHEN** "jdoe" selects "Prusa MK4"
- **THEN** the note names "1 of 2 instances blocked"
