## MODIFIED Requirements

### Requirement: My bookings
`/bookings` SHALL list the current user's bookings that have not ended, sorted by start. Cancelled bookings SHALL be shown only with the filter "show cancelled". Holders of "View bookings" SHALL get a second tab "All bookings" (see below). The navigation SHALL have the entry "My bookings" for signed-in users.

#### Scenario: Upcoming bookings
- **GIVEN** "jdoe" has bookings on Monday and Wednesday and one that ended yesterday
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the Monday and Wednesday bookings are listed in this order

#### Scenario: No tab for bookings made for others
- **GIVEN** "assistant" holds "book for others" but not "View bookings"
- **WHEN** "assistant" opens `/bookings`
- **THEN** only the bookings for "assistant" are listed and there are no tabs

### Requirement: Booking details page
`/bookings/{id}` SHALL show the user the booking is for, the booking user, the interval, the resources with option values and prices, the total, the note, the booking attribute values, the reminder flag and the booking history. Users who may not see the booking (see bookings) SHALL get "not found".

#### Scenario: Foreign booking
- **GIVEN** a booking of "jdoe"
- **WHEN** "anna" opens its details page
- **THEN** "not found" is shown

## ADDED Requirements

### Requirement: All bookings
The tab "All bookings" SHALL list bookings of all users with interval, resources, user the booking is for, booking user, total and status. Filters: period (default: from today, open end), resource, text search on username, email and full name, and "show cancelled". The list SHALL be sorted by start and paged.

#### Scenario: Filter by resource
- **GIVEN** "desk" holds "View bookings"; bookings exist for "Laser cutter" and "Prusa MK4"
- **WHEN** "desk" filters by "Laser cutter"
- **THEN** only bookings with "Laser cutter" are listed

### Requirement: History on the details page
The details page SHALL list the history entries newest first, each with time, acting user and a summary ("note and interval changed"). Selecting a change entry SHALL show each changed field as lines: unchanged lines plain, removed lines red with "−", added lines green with "+". Multi-line notes SHALL be compared line by line; resources and attributes SHALL use one line per item.

#### Scenario: Show a note change
- **GIVEN** a history entry where the note changed from "PLA\nRoom 2" to "PETG\nRoom 2"
- **WHEN** the user selects the entry
- **THEN** "− PLA" is shown in red, "+ PETG" in green and "Room 2" plain
