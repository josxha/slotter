## MODIFIED Requirements

### Requirement: Resource selection
The booking page SHALL show the resources the user may book for themselves as selectable chips (several selectable), with group filter chips above; selected groups limit the shown resources, selected resources stay shown. `/book?resource={id}` SHALL preselect that resource. When staff change a booking, the edit form SHALL list the resources and option values the booking's user may use, or all with "book without access"; resources already on the booking SHALL stay selectable.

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

### Requirement: Booking form fields
After resources, the page SHALL ask for the duration in hours in steps of the common slot grid, at least the longest minimum duration of the selected resources. After the start time, it SHALL show a selection per assigned option with the values the user may use, a note and the checkbox "send reminder", on by default.

#### Scenario: Required option
- **GIVEN** "Prusa MK4" with required option "Material"
- **WHEN** the user selects "Prusa MK4" and a start time
- **THEN** the page shows a required selection "Material" with the values the user may use

#### Scenario: Time choices follow the slot grid
- **GIVEN** "Prusa MK4" with slot length 30 and "Laser cutter" with slot length 15 are selected
- **WHEN** the user opens the start times (booking page) or the start selection (edit form)
- **THEN** only times on both grids (every 30 minutes) are offered

#### Scenario: Duration steps
- **GIVEN** "Prusa MK4" with slot length 30 and "Laser cutter" with slot length 15 are selected
- **WHEN** the user enters the duration
- **THEN** only multiples of 30 minutes are accepted

### Requirement: Live check and price
The edit form SHALL show the result of the rule and conflict check for the current input while staff edit it. The details step of the booking page SHALL show the duration, the price per hour of each resource and the total price in the configured currency, and the result of the rule check for option values and attributes. Saving SHALL check again on the server; if the time was taken in the meantime, the page SHALL return to the start times without the taken time and without an error message.

#### Scenario: Conflict shown before saving
- **GIVEN** "Laser cutter" is booked Monday 13:00–14:00
- **WHEN** staff change another booking of "Laser cutter" to Monday 13:30–14:30 in the edit form
- **THEN** the form shows "Laser cutter is already booked 13:00–14:00" and the save button is disabled

#### Scenario: Taken in the meantime
- **GIVEN** the user selected "Laser cutter" Monday 13:00–14:00
- **WHEN** another user books it first and the user saves
- **THEN** Monday's start times are shown again without 13:00 and no error message is shown

## ADDED Requirements

### Requirement: Day selection
After the duration, the page SHALL show a month calendar starting with the current month. Days with at least one free start time SHALL be selectable; past days and days without free start time SHALL be disabled. The user SHALL move between months. If the shown month has no free start time, the page SHALL say so.

#### Scenario: Fully booked day
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 12:00–18:00 and opening hours are Monday 12:00–18:00
- **WHEN** the user selects "Laser cutter" and 1 hour
- **THEN** Monday is disabled in the calendar

### Requirement: Start times
After a day is selected, the page SHALL show every free start time of that day on the common slot grid as "start–end", end = start + duration. A start time SHALL be free if a booking of all selected resources for the user with this interval passes the rules of the resources (booking access, opening hours with end rule, minimum duration, start not in the past) and the conflict check.

#### Scenario: Start times around a booking
- **GIVEN** "Laser cutter" (slot 30, 1 instance) opens Monday 12:00–18:00 with end rule "within opening hours" and is booked 14:00–15:00
- **WHEN** the user selects 1 hour and Monday
- **THEN** the start times are 12:00, 12:30, 13:00, 15:00, 15:30, 16:00, 16:30 and 17:00

### Requirement: Staff edit form
`/bookings/{id}/edit` SHALL keep the form with date, start and end on the slot grid, option values, note, attributes and reminder, so that staff can set exact times and extend running bookings.

#### Scenario: Extend a running booking
- **GIVEN** a running booking of "jdoe" 13:00–15:00
- **WHEN** "assistant" sets the end to 16:00 in the edit form
- **THEN** the form shows the check result and the new price
