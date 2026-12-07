## ADDED Requirements

### Requirement: No free row when all instances are blocked
A resource with several instances SHALL NOT get the extra free row (see "Compact rows for instances") on a day on which a blocked time blocks all its instances. The rows of the blocked instances SHALL stay selectable outside the blocked time.

#### Scenario: All instances blocked
- **GIVEN** "Prusa MK4" with 2 instances has both instances blocked all Monday
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows with the blocked time and no free row

#### Scenario: Block of all instances for some hours
- **GIVEN** "Prusa MK4" with 2 instances has both instances blocked Monday 08:00–10:00 and is open until 18:00
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows without free row, and the slots from 10:00 are selectable in both rows
