## MODIFIED Requirements

### Requirement: Bookings and blocks in the grid
Each row SHALL show the uncancelled bookings and the blocks of the resource that overlap the day, each from start to end. Blocks SHALL show "Blocked" and their reason. Holders of "Manage blocks" SHALL open a block that belongs to no event in its form `/blocks/{id}`; for other viewers such a block SHALL NOT open. Blocks of events follow "Events in the grid".

#### Scenario: Cancelled booking
- **GIVEN** a cancelled booking of "Laser cutter" Monday 13:00–14:00
- **WHEN** the user opens Monday
- **THEN** no booking is shown for "Laser cutter" 13:00–14:00

#### Scenario: Block
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order"
- **WHEN** the user opens Monday
- **THEN** the row "Laser cutter" shows "Blocked: Out of order"

#### Scenario: Block without permission
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order" and "jdoe" holds no permission
- **WHEN** "jdoe" opens Monday
- **THEN** "Blocked: Out of order" is shown without a link

#### Scenario: Open a block
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order" and "desk" holds "Manage blocks"
- **WHEN** "desk" opens Monday and selects the block
- **THEN** the form of the block opens
