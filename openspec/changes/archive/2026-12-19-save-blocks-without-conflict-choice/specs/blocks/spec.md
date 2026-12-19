## MODIFIED Requirements

### Requirement: Conflicting bookings
A booking SHALL conflict with a block if it is not cancelled, has not ended, shares a resource with the block and, at some moment while the block is active, it and the other bookings together with the blocked instances of all blocks exceed the instances of that resource. Conflicting bookings SHALL NOT prevent saving a block and SHALL remain unchanged when it is saved.

#### Scenario: Booking in the period
- **GIVEN** "jdoe" has booked "Laser cutter" Wednesday 13:00–14:00
- **WHEN** an authorized user saves a block for "Laser cutter" Monday–Friday
- **THEN** the block is saved and the booking of "jdoe" conflicts with it

#### Scenario: Free instance left
- **GIVEN** "Prusa MK4" with 2 instances is booked once Wednesday 13:00–14:00
- **WHEN** a block with 1 instance is saved for that day
- **THEN** no booking conflicts with the block

#### Scenario: No interval changes
- **GIVEN** "jdoe" has booked "Laser cutter" Wednesday 13:00–14:00
- **WHEN** a block for "Laser cutter" Monday–Friday is saved
- **THEN** the block and the booking keep their intervals

#### Scenario: Two blocks over one booking
- **GIVEN** "jdoe" has booked "Laser cutter" Wednesday 13:00–14:00 and "Laser cutter" is blocked Monday–Friday
- **WHEN** a second block for "Laser cutter" Wednesday is saved
- **THEN** the booking of "jdoe" conflicts with both blocks

### Requirement: Change, end and delete a block
An authorized user SHALL change every field of a block; conflicting bookings SHALL NOT prevent the change (see "Conflicting bookings"). "End now" SHALL set the end of a running block to the current local time; a block that starts at or after the current time is not running. Deleting SHALL remove the block after confirmation. Ended blocks SHALL remain until deleted.

#### Scenario: Machine repaired
- **GIVEN** "Prusa MK4" is blocked since Monday 08:00 without end
- **WHEN** an authorized user chooses "end now" Wednesday 10:15
- **THEN** the block ends Wednesday 10:15 and "Prusa MK4" is bookable from then on

#### Scenario: Extend into a booking
- **GIVEN** a block Monday–Wednesday and a booking of "anna" Thursday 10:00–11:00 on the same resource
- **WHEN** the end is changed to Friday
- **THEN** the change is saved and the booking of "anna" conflicts with the block

#### Scenario: Only the reason changed
- **GIVEN** the booking of "jdoe" conflicts with a block
- **WHEN** an authorized user changes only the reason of that block
- **THEN** the change is saved and the booking of "jdoe" still conflicts with the block

## ADDED Requirements

### Requirement: Cancel a conflicting booking
An authorized user SHALL cancel a booking that conflicts with a block from that block, regardless of cancellation deadlines, with the same effects as any cancellation (history, event, email stating the period and reason of the block). The cancellation SHALL be rejected if the booking no longer conflicts with the block.

#### Scenario: Cancel a booking
- **GIVEN** the booking of "jdoe" conflicts with a block
- **WHEN** an authorized user cancels it from the block
- **THEN** the booking is cancelled by the acting user and "jdoe" gets the cancellation email

#### Scenario: No longer conflicting
- **GIVEN** the booking of "jdoe" Wednesday 13:00–14:00 conflicts with a block Monday–Friday
- **WHEN** the end of the block is changed to Tuesday before the user cancels the booking from the block
- **THEN** the cancellation is rejected and the booking is not cancelled

### Requirement: Conflicting bookings remain valid
A booking that conflicts with a block SHALL remain unchanged and valid until it is cancelled. A change that keeps its interval and resources SHALL NOT be rejected because of blocks; a change of interval or resources SHALL be checked against blocks like a new booking.

#### Scenario: Note of a conflicting booking
- **GIVEN** a booking of "jdoe" Wednesday 13:00–14:00 that conflicts with a block
- **WHEN** "assistant" changes only its note
- **THEN** the change is saved

#### Scenario: Move a conflicting booking
- **GIVEN** the same booking
- **WHEN** "assistant" moves it to Wednesday 15:00–16:00, still inside the block
- **THEN** the change is rejected with the block conflict

## REMOVED Requirements

### Requirement: Only new conflicts are listed
**Reason**: Conflicts are no longer decided on save. The block's page lists all bookings that currently conflict with it.
**Migration**: See "Conflicting bookings" and block-management-ui "Conflicting bookings on the block page".

### Requirement: Cancel conflicting bookings
**Reason**: Cancelling no longer happens while saving a block; there is no list to confirm or show again.
**Migration**: See "Cancel a conflicting booking".

### Requirement: Kept bookings remain valid
**Reason**: No one chooses to keep a booking any more; the rule is unchanged under the name "Conflicting bookings remain valid".
**Migration**: See "Conflicting bookings remain valid".
