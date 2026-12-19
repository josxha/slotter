## ADDED Requirements

### Requirement: Conflicting bookings on the block page
`/blocks/{id}` SHALL list the bookings that conflict with the block (see blocks) with user, resources and interval, by start. Each SHALL offer "Cancel booking", which cancels it after confirmation. A cancelled or no longer conflicting booking SHALL disappear from the list. Without conflicting bookings the list SHALL NOT be shown.

#### Scenario: Conflicts listed
- **GIVEN** the booking of "jdoe" Wednesday 13:00–14:00 conflicts with a block for "Laser cutter"
- **WHEN** an authorized user opens the page of that block
- **THEN** the page lists the booking of "jdoe" for "Laser cutter" Wednesday 13:00–14:00

#### Scenario: Cancel from the list
- **GIVEN** the page of a block lists the booking of "jdoe"
- **WHEN** the user chooses "Cancel booking" and confirms
- **THEN** the booking of "jdoe" is cancelled and no longer listed

#### Scenario: No conflicts
- **GIVEN** no booking conflicts with a block
- **WHEN** an authorized user opens the page of that block
- **THEN** no list of conflicting bookings is shown

### Requirement: Page after saving a block
After a block is saved, the page of the block SHALL be shown with "Block saved. 2 bookings conflict with it." (number of conflicting bookings, singular for one) if bookings conflict with it; otherwise the block list SHALL be shown with "Block saved.".

#### Scenario: Save over a booking
- **GIVEN** "jdoe" has booked "Laser cutter" Wednesday 13:00–14:00
- **WHEN** an authorized user saves a block for "Laser cutter" Monday–Friday
- **THEN** the page of the block is shown with "Block saved. 1 booking conflicts with it." and lists the booking of "jdoe"

## REMOVED Requirements

### Requirement: Conflict dialog
**Reason**: Saving a block no longer asks about conflicting bookings.
**Migration**: Cancel conflicting bookings from the block's page (see "Conflicting bookings on the block page").
