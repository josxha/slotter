## ADDED Requirements

### Requirement: Booking ID and interval in lists
The view "All bookings" SHALL show the ID of each booking; "My bookings" SHALL NOT show it. The booking details page SHALL show the ID to every user who may open it. The text search of "All bookings" SHALL also find a booking by its ID. Both views SHALL show each interval as date, start time and end time in the short format of the UI language, e.g. "14.01.2030 09:00–11:00" in German, and with the end date if the booking ends on a later day, e.g. "14.01.2030 09:00 – 15.01.2030 11:00".

#### Scenario: No ID in my bookings
- **GIVEN** "jdoe" has a booking with ID 42
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the booking does not show its ID

#### Scenario: ID in all bookings
- **GIVEN** "desk" holds "View bookings" and bookings with ID 42 and 43 exist
- **WHEN** "desk" opens "All bookings"
- **THEN** the bookings show the IDs 42 and 43

#### Scenario: ID on the details page
- **GIVEN** "jdoe" has a booking with ID 42
- **WHEN** "jdoe" opens its details page
- **THEN** the details page shows the ID 42

#### Scenario: Search by ID
- **GIVEN** "desk" holds "View bookings" and bookings with ID 42 and 43 exist
- **WHEN** "desk" searches "42" in "All bookings"
- **THEN** only the booking with ID 42 is listed

#### Scenario: Interval on one day
- **GIVEN** the UI language is German
- **AND** "jdoe" has a booking Monday 14 January 2030 09:00–11:00
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the booking shows "14.01.2030 09:00–11:00"

#### Scenario: Interval over two days
- **GIVEN** the UI language is German
- **AND** "jdoe" has a booking from Monday 14 January 2030 09:00 to Tuesday 15 January 2030 11:00
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the booking shows "14.01.2030 09:00 – 15.01.2030 11:00"

### Requirement: Start times over several days
A start time whose end lies on a later day SHALL show the end with abbreviated weekday and date without year, e.g. "09:00 – Mi. 16.01. 09:00" in German. Start times that end on the same day SHALL show only the times, without spaces around the dash; an end with a date SHALL be set off by spaces around the dash, as in the lists.

#### Scenario: Two-day lending
- **GIVEN** the UI language is German
- **AND** "Camera" (slot 60) is open around the clock
- **WHEN** the user selects "Camera", 48 hours and Monday 14 January 2030
- **THEN** the start time 09:00 reads "09:00 – Mi. 16.01. 09:00"

### Requirement: Notices on the booking page
Blocked times and events shown on the booking page (see "Blocked times on the booking page") SHALL be shown as information. A notice SHALL be shown as a warning only while the selected start time and duration overlap it and it concerns the resource of the booking: the selected resource or, with "any" of a group, the resource chosen for the booking. Notices of the other resources of the group, and all notices of the group before a resource is chosen, SHALL stay information.

#### Scenario: Notice without conflict
- **GIVEN** "Laser cutter" is blocked Tuesday 08:00–18:00 with reason "Maintenance"
- **WHEN** "jdoe" selects "Laser cutter", 1 hour, Monday and 13:00
- **THEN** the note about the blocked time is shown as information

#### Scenario: Blocked resource of the group not chosen
- **GIVEN** "Prusa MK4" is blocked Monday 13:00–14:00 with reason "Maintenance" and "Prusa XL" is free
- **WHEN** the user with "any" of "3D printing" selects Monday 13:00–14:00
- **THEN** only "Prusa XL" is offered and preselected
- **AND** the note about the blocked time is shown as information

## MODIFIED Requirements

### Requirement: Blocked times on the booking page
For the selected resource, or each resource of a selected "any" of a group, the booking page SHALL show the blocked times that overlap the shown month and block all instances of the resource, with period ("until further notice" if open) and reason. A blocked time of only some instances SHALL NOT be shown, as a booking takes one instance. Start times and days SHALL be free only where no blocked time takes the last instance (see bookings).

#### Scenario: Broken machine
- **GIVEN** "Laser cutter" is blocked from Monday 08:00 without end with reason "Out of order"
- **WHEN** "jdoe" selects "Laser cutter"
- **THEN** the page shows "Laser cutter blocked from Monday 08:00 until further notice: Out of order" and no day from Monday on is selectable

#### Scenario: One of two printers blocked
- **GIVEN** "Prusa MK4" with 2 instances has a blocked time with 1 instance Monday 08:00–18:00 with reason "Maintenance"
- **WHEN** "jdoe" selects "Prusa MK4"
- **THEN** no note about a blocked time is shown and Monday is selectable
