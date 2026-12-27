## MODIFIED Requirements

### Requirement: Blocked instances
A block with "all" SHALL block every instance of each of its resources. A number n SHALL block n instances of each resource, at most all of them. A block of a device SHALL block that device, which is one instance of its set. Blocks SHALL NOT be bound to slots, opening hours or a minimum duration.

#### Scenario: One of two printers blocked
- **GIVEN** "Prusa MK4" with 2 instances and a block with 1 instance Monday 08:00–18:00
- **WHEN** "jdoe" books it Monday 13:00–14:00 and nothing else is booked
- **THEN** the booking is saved

#### Scenario: Number above instances
- **GIVEN** "Laser cutter" with 1 instance
- **WHEN** a block with 3 instances is saved for it
- **THEN** the one instance is blocked

#### Scenario: Device blocked
- **GIVEN** the set "Prusa MK4" with the devices "Prusa MK4 Left" and "Prusa MK4 Right" and a block of "Prusa MK4 Left" Monday 08:00–18:00
- **WHEN** "jdoe" books "Prusa MK4" Monday 13:00–14:00 and nothing else is booked
- **THEN** the booking is saved and a second booking at that time is rejected

### Requirement: Blocks overlap
Blocks of the same resource MAY overlap. At every moment the blocked instances of a set SHALL be the sum over the blocks of the set plus the number of its devices that are blocked, a device blocked by several blocks counting once, at most all instances. For a single resource the sum over its blocks SHALL apply, at most its one instance.

#### Scenario: Two partial blocks
- **GIVEN** "Prusa MK4" with 2 instances and two blocks with 1 instance each, both Monday 08:00–18:00
- **WHEN** "jdoe" books it Monday 13:00–14:00
- **THEN** the booking is rejected

#### Scenario: Same device blocked twice
- **GIVEN** the set "Prusa MK4" with the devices "Prusa MK4 Left" and "Prusa MK4 Right" and two blocks of "Prusa MK4 Left", both Monday 08:00–18:00
- **WHEN** "jdoe" books "Prusa MK4" Monday 13:00–14:00
- **THEN** the booking is saved

#### Scenario: Device and set blocked
- **GIVEN** the set "Prusa MK4" with the devices "Prusa MK4 Left" and "Prusa MK4 Right", a block of "Prusa MK4 Left" and a block of 1 instance of "Prusa MK4", both Monday 08:00–18:00
- **WHEN** "jdoe" books "Prusa MK4" Monday 13:00–14:00
- **THEN** the booking is rejected
