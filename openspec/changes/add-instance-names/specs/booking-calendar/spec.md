## ADDED Requirements

### Requirement: No instance names in rows
Rows and their entries SHALL NOT show instance names, also for blocks of selected instances, because bookings are not bound to an instance. A block of selected instances SHALL be shown like a block of the same number of instances.

#### Scenario: Selected instance blocked
- **GIVEN** "Prusa MK4" with the instances "1", "2" and "3" and a block of instance "2" Monday 08:00–12:00 with reason "Broken nozzle"
- **WHEN** the user opens Monday
- **THEN** one row of "Prusa MK4" shows "Blocked" with "Broken nozzle" and no row or entry names "2"
