## MODIFIED Requirements

### Requirement: Block data
A block SHALL have one or more resources, each at most once, a start, an optional end (local wall-clock times, start inclusive, end exclusive; no end = until further notice), blocked instances ("all", 1–99, or selected instances, see "Blocked instances"), a reason (required, at most 200 characters after trimming), the creating user and the time of creation. The end SHALL be after the start.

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

### Requirement: Blocked instances
A block with "all" SHALL block every instance of each of its resources. A number n SHALL block n instances of each resource, at most all of them. With selected instances, a block SHALL block the named instances of each resource with several instances, at least one per such resource, and every instance of its resources with one instance. Blocks SHALL NOT be bound to slots, opening hours or a minimum duration.

#### Scenario: One of two printers blocked
- **GIVEN** "Prusa MK4" with 2 instances and a block with 1 instance Monday 08:00–18:00
- **WHEN** "jdoe" books it Monday 13:00–14:00 and nothing else is booked
- **THEN** the booking is saved

#### Scenario: Number above instances
- **GIVEN** "Laser cutter" with 1 instance
- **WHEN** a block with 3 instances is saved for it
- **THEN** the one instance is blocked

#### Scenario: Selected instance blocked
- **GIVEN** "Prusa MK4" with the instances "1", "2" and "3"
- **WHEN** an authorized user saves a block of instance "2" of "Prusa MK4" Monday 08:00–18:00 with reason "Broken nozzle"
- **THEN** the block names instance "2" of "Prusa MK4" and 2 instances stay bookable

#### Scenario: Resource without selected instance
- **GIVEN** "Prusa MK4" with the instances "1" and "2"
- **WHEN** a block with selected instances is saved for "Prusa MK4" without selecting an instance
- **THEN** the save is rejected with a message at the instances

### Requirement: Blocks overlap
Blocks of the same resource MAY overlap. At every moment the blocked instances of a resource SHALL be the distinct selected instances of its blocks plus the sum of the numbers of its other blocks, at most all instances.

#### Scenario: Two partial blocks
- **GIVEN** "Prusa MK4" with 2 instances and two blocks with 1 instance each, both Monday 08:00–18:00
- **WHEN** "jdoe" books it Monday 13:00–14:00
- **THEN** the booking is rejected

#### Scenario: Same instance blocked twice
- **GIVEN** "Prusa MK4" with the instances "1" and "2" and two blocks of instance "1", both Monday 08:00–18:00
- **WHEN** "jdoe" books it Monday 13:00–14:00
- **THEN** the booking is saved

## ADDED Requirements

### Requirement: Removing a blocked instance
Removing an instance SHALL be rejected while a block that has not ended selects it; the message SHALL name the block's reason and period. Blocks that have ended SHALL keep showing the name the instance had. Renaming an instance SHALL show the new name in its blocks.

#### Scenario: Instance in a current block
- **GIVEN** a block of instance "2" of "Prusa MK4" without end
- **WHEN** an authorized user removes instance "2" from "Prusa MK4"
- **THEN** the save is rejected naming the block

#### Scenario: Instance in an ended block
- **GIVEN** a block of instance "2" of "Prusa MK4" that ended yesterday
- **WHEN** an authorized user removes instance "2" from "Prusa MK4"
- **THEN** the save succeeds and the ended block still names instance "2"
