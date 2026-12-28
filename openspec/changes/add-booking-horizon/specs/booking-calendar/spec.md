## MODIFIED Requirements

### Requirement: Select a time in the grid
In every row of a resource the viewer may book for themselves, the viewer SHALL select a time by clicking a slot or by dragging from a start slot to an end slot within the row. The selection SHALL follow the resource's slot grid, cover only free slots (open for the viewer, not ended, free instance of the resource), start within the booking horizon unless the viewer holds "Ignore booking horizon" and last at least the minimum duration from the start slot.

#### Scenario: Drag over free slots
- **GIVEN** "Laser cutter" (slot 30) is free Monday 13:00–15:00 and "jdoe" may book it
- **WHEN** "jdoe" drags from the slot 13:00 to the slot 14:30
- **THEN** the booking page opens with "Laser cutter", Monday 13:00–15:00

#### Scenario: Click uses the minimum duration
- **GIVEN** "Laser cutter" with slot 30 and minimum duration 60 minutes is free Monday 13:00–14:00
- **WHEN** "jdoe" clicks the slot 13:00
- **THEN** the booking page opens with "Laser cutter", Monday 13:00–14:00

#### Scenario: Selection stops at a booking
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 14:00–15:00
- **WHEN** "jdoe" drags from 13:00 to 15:30
- **THEN** the selection ends at 14:00

#### Scenario: Highlight shows the booked interval
- **GIVEN** "Laser cutter" with slot 30 and minimum duration 60 minutes is free Monday 13:00–14:00
- **WHEN** "jdoe" presses the slot 13:00
- **THEN** the slots 13:00 and 13:30 are marked as selected

#### Scenario: Minimum duration reaches a taken slot
- **GIVEN** "Laser cutter" with slot 30 and minimum duration 60 minutes is free Monday 13:30–14:00 and booked 14:00–15:00
- **WHEN** "jdoe" clicks the slot 13:30
- **THEN** nothing is selected

#### Scenario: No selection without access
- **GIVEN** "jdoe" has no booking access to "Laser cutter"
- **WHEN** "jdoe" clicks a free slot of "Laser cutter"
- **THEN** nothing is selected

#### Scenario: No selection beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes is free all day and it is Monday 09:00
- **WHEN** "jdoe" clicks the slot 13:00 on Tuesday next week
- **THEN** nothing is selected

#### Scenario: Selection ends beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and minimum duration 60 minutes is free all day and it is Monday 13:30
- **WHEN** "jdoe" clicks the slot 13:00 on Monday next week
- **THEN** the booking page opens with "Laser cutter", Monday next week 13:00–14:00
