# blocks Specification

## Purpose

Blocks make resources unavailable for a period, for example while a machine is broken or in maintenance, and decide what happens to bookings in that period.

## Requirements

### Requirement: Block data
A block SHALL have one or more resources, each at most once and each with a number of blocked instances ("all" or 1–99), a start, an optional end (local wall-clock times, start inclusive, end exclusive; no end = until further notice), a reason (required, at most 200 characters after trimming), the creating user and the time of creation. The end SHALL be after the start.

#### Scenario: Create a block
- **WHEN** an authorized user saves "Laser cutter" from Monday 08:00 to Friday 18:00 with reason "Out of order"
- **THEN** a block exists for "Laser cutter" with that interval, all instances and reason "Out of order"

#### Scenario: Until further notice
- **WHEN** an authorized user saves "Prusa MK4" from Monday 08:00 without end with reason "Broken nozzle"
- **THEN** "Prusa MK4" is blocked from Monday 08:00 on without end

#### Scenario: End before start
- **WHEN** a block is saved from Monday 10:00 to Monday 09:00
- **THEN** the save is rejected with a message at the end

#### Scenario: Missing reason
- **WHEN** a block is saved with an empty reason
- **THEN** the save is rejected with a message at the reason

#### Scenario: Different numbers per set
- **GIVEN** the sets "Prusa MK4" and "Bambu X1" with 2 members each
- **WHEN** an authorized user saves one block with 1 instance of "Prusa MK4" and all instances of "Bambu X1"
- **THEN** the block blocks 1 instance of "Prusa MK4" and 2 instances of "Bambu X1"

### Requirement: Blocks are not bookings
A block SHALL NOT be a booking: it SHALL NOT appear in booking lists, have a price, a user it is for, booking emails or reminders, and SHALL NOT count as usage of a resource.

#### Scenario: Event block
- **GIVEN** "Laser cutter" is blocked Monday 14:00–17:00 with reason "Workshop"
- **WHEN** an authorized user opens all bookings
- **THEN** no booking for "Laser cutter" Monday 14:00–17:00 is listed

### Requirement: Blocked instances
A resource of a block with "all" SHALL be blocked with every instance. A number n SHALL block n of its instances, at most all of them. A block of a member SHALL block that member, which is one instance of its set. Blocks SHALL NOT be bound to slots, opening hours or a minimum duration.

#### Scenario: One of two printers blocked
- **GIVEN** "Prusa MK4" with 2 instances and a block with 1 instance Monday 08:00–18:00
- **WHEN** "jdoe" books it Monday 13:00–14:00 and nothing else is booked
- **THEN** the booking is saved

#### Scenario: Number above instances
- **GIVEN** "Laser cutter" with 1 instance
- **WHEN** a block with 3 instances is saved for it
- **THEN** the one instance is blocked

#### Scenario: Member blocked
- **GIVEN** the set "Prusa MK4" with the members "Prusa MK4 Left" and "Prusa MK4 Right" and a block of "Prusa MK4 Left" Monday 08:00–18:00
- **WHEN** "jdoe" books "Prusa MK4" Monday 13:00–14:00 and nothing else is booked
- **THEN** the booking is saved and a second booking at that time is rejected

### Requirement: Blocks overlap
Blocks of the same resource MAY overlap. At every moment the blocked instances of a set SHALL be the sum over the blocks of the set plus the number of its members that are blocked, a member blocked by several blocks counting once, at most all instances. For a single resource the sum over its blocks SHALL apply, at most its one instance.

#### Scenario: Two partial blocks
- **GIVEN** "Prusa MK4" with 2 instances and two blocks with 1 instance each, both Monday 08:00–18:00
- **WHEN** "jdoe" books it Monday 13:00–14:00
- **THEN** the booking is rejected

#### Scenario: Same member blocked twice
- **GIVEN** the set "Prusa MK4" with the members "Prusa MK4 Left" and "Prusa MK4 Right" and two blocks of "Prusa MK4 Left", both Monday 08:00–18:00
- **WHEN** "jdoe" books "Prusa MK4" Monday 13:00–14:00
- **THEN** the booking is saved

#### Scenario: Member and set blocked
- **GIVEN** the set "Prusa MK4" with the members "Prusa MK4 Left" and "Prusa MK4 Right", a block of "Prusa MK4 Left" and a block of 1 instance of "Prusa MK4", both Monday 08:00–18:00
- **WHEN** "jdoe" books "Prusa MK4" Monday 13:00–14:00
- **THEN** the booking is rejected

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

### Requirement: Booking over a block
Creating or changing a booking SHALL be rejected if a resource has no free instance at some moment because of blocks and bookings. This SHALL apply to all users, including holders of `Administrator`. The message SHALL name the resource, the period and the reason of the block.

#### Scenario: Book a blocked resource
- **GIVEN** "Laser cutter" is blocked Monday 08:00–Friday 18:00 with reason "Out of order"
- **WHEN** "jdoe" books it Wednesday 13:00–14:00
- **THEN** the booking is rejected with "Laser cutter is blocked Monday 08:00–Friday 18:00: Out of order"

#### Scenario: Administrator
- **WHEN** an administrator books "Laser cutter" for "jdoe" Wednesday 13:00–14:00
- **THEN** the booking is rejected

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

### Requirement: Block events
The system SHALL record "block created", "block changed" and "block deleted" with the acting user, the resource names, the interval and the reason. Changes SHALL list the old and new values of changed fields.

#### Scenario: Log creation
- **WHEN** "assistant" blocks "Laser cutter" with reason "Out of order"
- **THEN** the event log contains "block created" naming "assistant", "Laser cutter" and "Out of order"

### Requirement: Blocks of deleted resources and accounts
Deleting a resource SHALL remove it from all blocks and delete blocks without resources left, recorded as "block changed" or "block deleted". Deleting an account SHALL keep its blocks; they SHALL show "deleted user" as creator.

#### Scenario: Last resource deleted
- **GIVEN** a block for "Old printer" only
- **WHEN** "Old printer" is deleted
- **THEN** the block no longer exists

#### Scenario: Creator deleted
- **GIVEN** "ben" created a block
- **WHEN** the account "ben" is deleted
- **THEN** the block remains and shows "deleted user"

### Requirement: Blocks of events
A scheduled event SHALL have one block per blocked resource with the event's period, occupied instances and the event name as reason (see events). These blocks SHALL be created, changed and removed only together with their event, and SHALL NOT be recorded as block events. Changing, ending or deleting them as blocks SHALL be rejected.

#### Scenario: Edit an event's block
- **GIVEN** the event "Laser cutter introduction" occupies "Laser cutter"
- **WHEN** an authorized user tries to change its block through the block functions
- **THEN** the change is rejected with "this block belongs to an event"

#### Scenario: Event cancelled
- **GIVEN** the same event
- **WHEN** the event is cancelled
- **THEN** its block no longer exists and no "block deleted" entry is recorded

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
