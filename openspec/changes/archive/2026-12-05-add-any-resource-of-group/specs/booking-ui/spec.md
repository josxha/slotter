## MODIFIED Requirements

### Requirement: Start times
After a day is selected, the page SHALL show every free start time of that day on the common slot grid as "start–end", end = start + duration. A start time SHALL be free if, for each selected resource, and for each "any" of a group at least one of its resources, a booking for the user with this interval passes the rules of the resource (booking access, opening hours with end rule, minimum duration, start not in the past) and the conflict check.

#### Scenario: Start times around a booking
- **GIVEN** "Laser cutter" (slot 30, 1 instance) opens Monday 12:00–18:00 with end rule "within opening hours" and is booked 14:00–15:00
- **WHEN** the user selects 1 hour and Monday
- **THEN** the start times are 12:00, 12:30, 13:00, 15:00, 15:30, 16:00, 16:30 and 17:00

#### Scenario: One free resource of a group is enough
- **GIVEN** "Prusa MK4" is booked Monday 14:00–15:00 and "Prusa XL" is free all day; both in "3D printing", slot 30, open 12:00–18:00
- **WHEN** the user selects "any" of "3D printing", 1 hour and Monday
- **THEN** 14:00 is offered

## ADDED Requirements

### Requirement: Any of a group
For each selected group with at least two resources the user may book for themselves, the booking page SHALL offer a chip "any" directly before the group's resources. Selecting it SHALL deselect single resources of that group, and selecting a single resource of the group SHALL deselect it. It can be combined with resources of other groups.

#### Scenario: Any chip for a selected group
- **GIVEN** "Prusa MK4", "Prusa XL" and "Bambu X1" in group "3D printing"; "jdoe" has access to "Prusa MK4" and "Prusa XL" only
- **WHEN** "jdoe" selects the group chip "3D printing"
- **THEN** the chip "any" is shown directly before "Prusa MK4" and "Prusa XL"

#### Scenario: Any deselects single resources of the group
- **GIVEN** "Prusa MK4" is selected
- **WHEN** the user selects "any" of "3D printing"
- **THEN** "Prusa MK4" is no longer selected

#### Scenario: Single resource deselects any
- **GIVEN** "any" of "3D printing" is selected
- **WHEN** the user selects "Prusa MK4"
- **THEN** "any" of "3D printing" is no longer selected

#### Scenario: No any with one resource
- **GIVEN** "jdoe" may book only one resource of group "Laser"
- **WHEN** "jdoe" selects the group chip "Laser"
- **THEN** no chip "any" is shown for "Laser"

### Requirement: Resource choice
For each "any" of a group, the page SHALL show after the start time the resources of the group that are free for the chosen interval, sorted by name with price per hour, the first preselected. Option values, details and price SHALL then follow for the chosen resources. The booking SHALL contain the chosen resource. If no resource of a group is free any more when the start time is selected, the page SHALL return to the start times of the day without a message.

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
