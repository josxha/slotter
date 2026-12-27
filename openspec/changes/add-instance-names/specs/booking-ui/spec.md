## MODIFIED Requirements

### Requirement: Blocks on the booking page
For the selected resource, or each resource of a selected "any" of a group, the booking page SHALL show the blocks that overlap the shown month and block all instances of the resource, with period ("until further notice" if open) and reason. A block of a number of instances SHALL NOT be shown, as a booking takes one instance (selected instances: see "Blocks of selected instances on the booking page"). Start times and days SHALL be free only where no block takes the last instance (see bookings).

#### Scenario: Broken machine
- **GIVEN** "Laser cutter" is blocked from Monday 08:00 without end with reason "Out of order"
- **WHEN** "jdoe" selects "Laser cutter"
- **THEN** the page shows "Laser cutter blocked from Monday 08:00 until further notice: Out of order" and no day from Monday on is selectable

#### Scenario: One of two printers blocked
- **GIVEN** "Prusa MK4" with 2 instances has a block with 1 instance Monday 08:00–18:00 with reason "Maintenance"
- **WHEN** "jdoe" selects "Prusa MK4"
- **THEN** no note about a block is shown and Monday is selectable

## ADDED Requirements

### Requirement: Blocks of selected instances on the booking page
The booking page SHALL show a block of selected instances that overlaps the shown month with the resource, the instance names, period and reason, as a hint which instances not to use. Days and start times SHALL stay free as long as another instance is free.

#### Scenario: Selected instance blocked
- **GIVEN** "Prusa MK4" with the instances "1" and "2" has a block of instance "2" Monday 08:00–18:00 with reason "Broken nozzle"
- **WHEN** "jdoe" selects "Prusa MK4"
- **THEN** the page shows "Prusa MK4 2 blocked Monday 08:00–18:00: Broken nozzle" and Monday is selectable
