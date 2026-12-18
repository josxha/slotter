## MODIFIED Requirements

### Requirement: Live check and price
The edit form SHALL show the result of the rule and conflict check for the current input while staff edit it. The details step of the booking page SHALL show the duration, the price of the booking with its unit and the total price in the configured currency, and the result of the rule check for option values and attributes. Saving SHALL check again on the server; if the time was taken in the meantime, the page SHALL return to the start times without the taken time and without an error message.

#### Scenario: Conflict shown before saving
- **GIVEN** "Laser cutter" is booked Monday 13:00–14:00
- **WHEN** staff change another booking of "Laser cutter" to Monday 13:30–14:30 in the edit form
- **THEN** the form shows "Laser cutter is already booked 13:00–14:00" and the save button is disabled

#### Scenario: Taken in the meantime
- **GIVEN** the user selected "Laser cutter" Monday 13:00–14:00
- **WHEN** another user books it first and the user saves
- **THEN** Monday's start times are shown again without 13:00 and no error message is shown

#### Scenario: Day price in the details step
- **GIVEN** "Sewing machine" with price 20.00 per day is free Monday 12:00–18:00 for "jdoe"
- **WHEN** "jdoe" opens `/book?resource=7&start=2026-03-02T12:00&end=2026-03-02T18:00`
- **THEN** the details step shows the price "20.00 € / day"
- **AND** the details step shows the total "5.00 €"

### Requirement: Resource choice
For "any" of a group, the page SHALL show after the start time the resources of the group that are free for the chosen interval, sorted by name with their price and its unit, the first preselected. Option values, details and price SHALL then follow for the chosen resource. The booking SHALL contain the chosen resource. If no resource of the group is free any more when the start time is selected, the page SHALL return to the start times of the day without a message.

#### Scenario: Only free resources
- **GIVEN** "Prusa MK4" is booked Monday 14:00–15:00 and "Prusa XL" is free
- **WHEN** the user with "any" of "3D printing" selects Monday 14:00–15:00
- **THEN** only "Prusa XL" is offered and preselected

#### Scenario: Booking stores the chosen resource
- **GIVEN** "Prusa MK4" and "Prusa XL" are free Monday 12:00–13:00
- **WHEN** the user with "any" of "3D printing" chooses "Prusa XL" and saves
- **THEN** the booking contains "Prusa XL"

#### Scenario: Taken meanwhile
- **GIVEN** 14:00 is offered for "any" of "3D printing", then both printers are booked 14:00–15:00 by others
- **WHEN** the user selects 14:00
- **THEN** no resource choice is shown and 14:00 is no longer offered
