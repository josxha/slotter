## MODIFIED Requirements

### Requirement: Slot length and minimum duration
The slot length SHALL be between 5 minutes and 1 day (1440 minutes) and divide 1440 without remainder. The minimum booking duration SHALL be empty (one slot) or a multiple of the slot length.

#### Scenario: Invalid slot length
- **WHEN** a resource is saved with slot length 25 minutes
- **THEN** the save is rejected because 25 does not divide 1440

#### Scenario: Minimum duration not a multiple
- **WHEN** a resource with slot length 30 minutes is saved with minimum duration 45 minutes
- **THEN** the save is rejected with a message at the minimum duration

#### Scenario: Slot length of one day
- **WHEN** a resource is saved with slot length 1440 minutes
- **THEN** the save succeeds

#### Scenario: Lent by the day
- **GIVEN** "Sewing machine" with slot length 1440 minutes and "Lab" open every day 00:00–24:00
- **WHEN** the interval Monday 00:00 to Tuesday 00:00 is checked
- **THEN** no violation is reported

#### Scenario: Day slots start at midnight
- **GIVEN** the same resource
- **WHEN** the interval Monday 10:00 to Tuesday 10:00 is checked
- **THEN** only "not on a slot boundary" is reported
