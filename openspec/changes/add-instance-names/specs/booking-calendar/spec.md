## ADDED Requirements

### Requirement: Selected instances in blocked entries
A blocked entry of a block with selected instances SHALL name the instance it stands for, in addition to the reason. Its row SHALL be chosen as in "Blocked instances in rows"; rows SHALL still not represent instances.

#### Scenario: Named blocked instance
- **GIVEN** "Prusa MK4" with the instances "1", "2" and "3" and a block of instance "2" Monday 08:00–18:00 with reason "Broken nozzle"
- **WHEN** the user opens Monday
- **THEN** one row of "Prusa MK4" shows a blocked entry naming "2" and "Broken nozzle"
