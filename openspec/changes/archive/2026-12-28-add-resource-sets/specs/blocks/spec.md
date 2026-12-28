## MODIFIED Requirements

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
