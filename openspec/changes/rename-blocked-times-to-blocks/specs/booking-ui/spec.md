## RENAMED Requirements

- FROM: `### Requirement: Blocked times on the booking page`
- TO: `### Requirement: Blocks on the booking page`

## MODIFIED Requirements

### Requirement: Blocks on the booking page
For the selected resource, or each resource of a selected "any" of a group, the booking page SHALL show the blocks that overlap the shown month and block all instances of the resource, with period ("until further notice" if open) and reason. A block of only some instances SHALL NOT be shown, as a booking takes one instance. Start times and days SHALL be free only where no block takes the last instance (see bookings).

#### Scenario: Broken machine
- **GIVEN** "Laser cutter" is blocked from Monday 08:00 without end with reason "Out of order"
- **WHEN** "jdoe" selects "Laser cutter"
- **THEN** the page shows "Laser cutter blocked from Monday 08:00 until further notice: Out of order" and no day from Monday on is selectable

#### Scenario: One of two printers blocked
- **GIVEN** "Prusa MK4" with 2 instances has a block with 1 instance Monday 08:00–18:00 with reason "Maintenance"
- **WHEN** "jdoe" selects "Prusa MK4"
- **THEN** no note about a block is shown and Monday is selectable

### Requirement: Notices on the booking page
Blocks and events shown on the booking page (see "Blocks on the booking page") SHALL be shown as information. A notice SHALL be shown as a warning only while the selected start time and duration overlap it and it concerns the resource of the booking: the selected resource or, with "any" of a group, the resource chosen for the booking. Notices of the other resources of the group, and all notices of the group before a resource is chosen, SHALL stay information.

#### Scenario: Notice without conflict
- **GIVEN** "Laser cutter" is blocked Tuesday 08:00–18:00 with reason "Maintenance"
- **WHEN** "jdoe" selects "Laser cutter", 1 hour, Monday and 13:00
- **THEN** the note about the block is shown as information

#### Scenario: Blocked resource of the group not chosen
- **GIVEN** "Prusa MK4" is blocked Monday 13:00–14:00 with reason "Maintenance" and "Prusa XL" is free
- **WHEN** the user with "any" of "3D printing" selects Monday 13:00–14:00
- **THEN** only "Prusa XL" is offered and preselected
- **AND** the note about the block is shown as information
