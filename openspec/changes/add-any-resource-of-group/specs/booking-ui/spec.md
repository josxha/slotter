## MODIFIED Requirements

### Requirement: Resource selection
The booking page SHALL show the resources the user may book for themselves as selectable chips (several selectable), with group filter chips above; selected groups limit the shown resources, selected resources stay shown. For each selected group with at least two such resources, the page SHALL offer a chip "Any of <group>"; it excludes single resources of that group. `/book?resource={id}` SHALL preselect that resource. When staff change a booking, the edit form SHALL list the resources and option values the booking's user may use, or all with "book without access"; resources already on the booking SHALL stay selectable.

#### Scenario: Only bookable resources
- **GIVEN** "jdoe" holds "book resources" and has access to "Prusa MK4" but not to "Laser cutter"
- **WHEN** "jdoe" opens `/book`
- **THEN** "Prusa MK4" is shown as chip and "Laser cutter" is not

#### Scenario: Group filter
- **GIVEN** "Prusa MK4" in group "3D printing" and "Laser cutter" in group "Laser"
- **WHEN** the user selects the group chip "Laser"
- **THEN** only "Laser cutter" is shown

#### Scenario: Values of the booking's user
- **GIVEN** value "Resin" is restricted to a role of "jdoe" that "assistant" does not have
- **WHEN** "assistant" edits a booking of "jdoe" for "Prusa MK4"
- **THEN** "Resin" is offered for "Material"

#### Scenario: Preselected resource
- **WHEN** the user opens `/book?resource=3`
- **THEN** the resource with id 3 is selected

#### Scenario: Any of a group
- **GIVEN** "Prusa MK4", "Prusa XL" and "Bambu X1" in group "3D printing"; "jdoe" has access to "Prusa MK4" and "Prusa XL" only
- **WHEN** "jdoe" selects the group chip "3D printing"
- **THEN** the chip "Any of 3D printing" is shown before "Prusa MK4" and "Prusa XL"

#### Scenario: Any excludes single resources of the group
- **GIVEN** "Prusa MK4" is selected
- **WHEN** the user selects "Any of 3D printing"
- **THEN** "Prusa MK4" is no longer selected

#### Scenario: No any with one resource
- **GIVEN** "jdoe" may book only one resource of group "Laser"
- **WHEN** "jdoe" selects the group chip "Laser"
- **THEN** no chip "Any of Laser" is shown

### Requirement: Start times
After a day is selected, the page SHALL show every free start time of that day on the common slot grid as "start–end", end = start + duration. A start time SHALL be free if, for each selected resource, and for each "Any of <group>" at least one of its resources, a booking for the user with this interval passes the rules of the resource (booking access, opening hours with end rule, minimum duration, start not in the past) and the conflict check.

#### Scenario: Start times around a booking
- **GIVEN** "Laser cutter" (slot 30, 1 instance) opens Monday 12:00–18:00 with end rule "within opening hours" and is booked 14:00–15:00
- **WHEN** the user selects 1 hour and Monday
- **THEN** the start times are 12:00, 12:30, 13:00, 15:00, 15:30, 16:00, 16:30 and 17:00

#### Scenario: Any of a group
- **GIVEN** "Prusa MK4" is booked Monday 14:00–15:00 and "Prusa XL" is free all day; both in "3D printing", slot 30, open 12:00–18:00
- **WHEN** the user selects "Any of 3D printing", 1 hour and Monday
- **THEN** 14:00 is offered

## ADDED Requirements

### Requirement: Resource choice
For each "Any of <group>", the page SHALL show after the start time the resources of the group that are free for the chosen interval, sorted by name with price per hour, the first preselected. Option values, details and price SHALL then follow for the chosen resources. The booking SHALL contain the chosen resource.

#### Scenario: Only free resources
- **GIVEN** "Prusa MK4" is booked Monday 14:00–15:00 and "Prusa XL" is free
- **WHEN** the user with "Any of 3D printing" selects Monday 14:00–15:00
- **THEN** only "Prusa XL" is offered and preselected

#### Scenario: Booking stores the chosen resource
- **GIVEN** "Prusa MK4" and "Prusa XL" are free Monday 12:00–13:00
- **WHEN** the user with "Any of 3D printing" chooses "Prusa XL" and saves
- **THEN** the booking contains "Prusa XL"
