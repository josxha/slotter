## MODIFIED Requirements

### Requirement: Used and blocked resources
An event SHALL use resources (the event works with them) and block resources (they cannot be used meanwhile), each resource at most once per kind, with a number of instances, "all" (default) or 1–99, at most the instances of the resource. A resource used and blocked SHALL have a number in both, together at most its instances. A scheduled event SHALL occupy these instances from start to end.

#### Scenario: Use the lasers, block the printer
- **WHEN** an authorized user saves an event using all instances of "Laser cutter" and blocking 1 of 2 instances of "Prusa MK4"
- **THEN** the event shows "Laser cutter" as used and "Prusa MK4" as blocked with 1 of 2 instances

#### Scenario: Use one printer and block another
- **GIVEN** "Prusa MK4" with 4 instances
- **WHEN** an authorized user saves an event using 1 instance of "Prusa MK4" and blocking 1 instance of "Prusa MK4"
- **THEN** the event shows "Prusa MK4" as used with 1 of 4 instances and as blocked with 1 of 4 instances

#### Scenario: Used and blocked instances exceed the resource
- **GIVEN** "Prusa MK4" with 4 instances
- **WHEN** an authorized user saves an event using 3 instances of "Prusa MK4" and blocking 2 instances of "Prusa MK4"
- **THEN** the save is rejected with "Prusa MK4: used and blocked instances together exceed its 4 instances."

#### Scenario: All instances used and some blocked
- **GIVEN** "Prusa MK4" with 4 instances
- **WHEN** an authorized user saves an event using all instances of "Prusa MK4" and blocking 1 instance of "Prusa MK4"
- **THEN** the save is rejected with "Prusa MK4: used and blocked instances together exceed its 4 instances."

#### Scenario: Book during an event
- **GIVEN** a scheduled event uses all instances of "Laser cutter" Monday 09:45–11:15
- **WHEN** "jdoe" books "Laser cutter" Monday 10:00–11:00
- **THEN** the booking is rejected with the conflict naming the event
