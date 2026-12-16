## MODIFIED Requirements

### Requirement: Resource selection
The booking page SHALL show the resources the user the booking is for may book for selection (several selectable), with a group filter; selected groups limit the shown resources, selected resources stay shown. `/book?resource={id}` SHALL preselect that resource. When staff change a booking, the edit form SHALL list the resources and option values the booking's user may use, or all with "book without access"; resources already on the booking SHALL stay selectable.

#### Scenario: Only bookable resources
- **GIVEN** "jdoe" holds "book resources" and has access to "Prusa MK4" but not to "Laser cutter"
- **WHEN** "jdoe" opens `/book`
- **THEN** "Prusa MK4" is offered and "Laser cutter" is not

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

### Requirement: Bookings page
`/bookings` SHALL list the current user's bookings that have not ended, sorted by start, and their event registrations (see event-registration-ui, "Registrations in my bookings"). Cancelled bookings SHALL be shown only with the filter "show cancelled". Holders of "View bookings" SHALL get a second view "All bookings" (see below). The navigation entry and the page title SHALL be "Bookings" for signed-in users; the view of the own bookings SHALL be "My bookings".

#### Scenario: Upcoming bookings
- **GIVEN** "jdoe" has bookings on Monday and Wednesday and one that ended yesterday
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the Monday and Wednesday bookings are listed in this order

#### Scenario: No tab for bookings made for others
- **GIVEN** "assistant" holds "book for others" but not "View bookings"
- **WHEN** "assistant" opens `/bookings`
- **THEN** only the bookings for "assistant" are listed and there is no view "All bookings"

#### Scenario: Navigation entry and title
- **GIVEN** a signed-in user
- **WHEN** the user opens `/bookings`
- **THEN** the navigation entry and the page title read "Bookings" (German "Buchungen")

### Requirement: All bookings
The view "All bookings" SHALL list bookings of all users with interval, resources, user the booking is for, booking user, total and status. Filters: period (default: from today, open end), resource, text search on username, email and full name, and "show cancelled". The list SHALL be sorted by start and paged.

#### Scenario: Filter by resource
- **GIVEN** "desk" holds "View bookings"; bookings exist for "Laser cutter" and "Prusa MK4"
- **WHEN** "desk" filters by "Laser cutter"
- **THEN** only bookings with "Laser cutter" are listed

### Requirement: History on the details page
The details page SHALL list the history entries newest first, each with time, acting user and a summary ("note and interval changed"). Selecting a change entry SHALL show each changed field as lines: unchanged lines plain, removed lines marked with "−", added lines marked with "+"; removed and added lines SHALL be distinguishable not only by the sign. Multi-line notes SHALL be compared line by line; resources and attributes SHALL use one line per item.

#### Scenario: Show a note change
- **GIVEN** a history entry where the note changed from "PLA\nRoom 2" to "PETG\nRoom 2"
- **WHEN** the user selects the entry
- **THEN** "− PLA" is shown as removed, "+ PETG" as added and "Room 2" plain

### Requirement: Day selection
After the duration, the page SHALL show the days of a month, starting with the current month. Days with at least one free start time SHALL be selectable; past days and days without free start time SHALL be disabled. The user SHALL move between months. If the shown month has no free start time, the page SHALL say so.

#### Scenario: Fully booked day
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 12:00–18:00 and opening hours are Monday 12:00–18:00
- **WHEN** the user selects "Laser cutter" and 1 hour
- **THEN** Monday is disabled in the calendar

### Requirement: Any of a group
For each selected group with at least two resources the user the booking is for may book, the booking page SHALL offer the choice "any" together with the group's resources. Selecting it SHALL deselect single resources of that group, and selecting a single resource of the group SHALL deselect it. It can be combined with resources of other groups.

#### Scenario: Any chip for a selected group
- **GIVEN** "Prusa MK4", "Prusa XL" and "Bambu X1" in group "3D printing"; "jdoe" has access to "Prusa MK4" and "Prusa XL" only
- **WHEN** "jdoe" selects the group chip "3D printing"
- **THEN** "any" is offered together with "Prusa MK4" and "Prusa XL"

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
- **THEN** no "any" is offered for "Laser"

