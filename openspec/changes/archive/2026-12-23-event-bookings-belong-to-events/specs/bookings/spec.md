## MODIFIED Requirements

### Requirement: Bookings of events
A booking of an event SHALL contain one resource, the event period and a link to the event, and SHALL be for no user. It SHALL be checked against blocks and bookings of other events (see events, "Resources must be available") and, for the responsible user, for access, self-booking and opening hours; not for slots, minimum duration or options. Its price SHALL be 0. It SHALL be created, changed and cancelled only through its event, with history entries, and SHALL NOT be recorded as booking events.

#### Scenario: Cancel an event booking directly
- **GIVEN** the event "Laser cutter introduction" uses "Laser cutter" with responsible "assistant"
- **WHEN** "assistant" tries to cancel the booking from the booking pages
- **THEN** the cancellation is rejected with "this booking belongs to an event"

#### Scenario: Event moved
- **GIVEN** the same event Monday 09:45–11:15
- **WHEN** the event is moved to Tuesday 09:45–11:15
- **THEN** its booking has the interval Tuesday 09:45–11:15 and a history entry "changed"

#### Scenario: Responsible user without access
- **GIVEN** "Laser cutter" is restricted to role "Laser" and "assistant" does not hold it
- **WHEN** an event using "Laser cutter" with responsible "assistant" is saved
- **THEN** the save is rejected with "Laser cutter: no permission for this resource"

#### Scenario: Outside the responsible user's opening hours
- **GIVEN** "Laser cutter" is open Monday 12:00–20:00 for "assistant"
- **WHEN** an event using "Laser cutter" Monday 09:45–11:15 with responsible "assistant" is saved
- **THEN** the save is rejected with "Laser cutter: outside opening hours"

#### Scenario: Odd times inside opening hours
- **GIVEN** "Laser cutter" has 30-minute slots and "assistant" holds a role schedule open Monday 07:00–22:00
- **WHEN** an event using "Laser cutter" Monday 09:45–11:15 with responsible "assistant" is saved
- **THEN** the event's booking Monday 09:45–11:15 is saved

### Requirement: View bookings permission
The system SHALL define the permission "View bookings". Holders and holders of `Administrator` SHALL list all bookings and open every booking. Other users SHALL open only bookings that are for them and the bookings of events they are responsible for; for other bookings, also bookings they made for others, they SHALL get "not found". "Book for others" SHALL NOT grant viewing.

#### Scenario: Staff without view permission
- **GIVEN** "assistant" holds "Book for others" but not "View bookings", and "anna" booked for herself
- **WHEN** "assistant" opens the booking of "anna"
- **THEN** "not found" is shown

#### Scenario: Booking made for another user
- **GIVEN** "assistant" holds "Book for others" and booked for "jdoe"
- **WHEN** "assistant" opens that booking
- **THEN** "not found" is shown

#### Scenario: Viewer
- **GIVEN** "desk" holds "View bookings"
- **WHEN** "desk" opens the booking of "anna"
- **THEN** the details are shown


#### Scenario: Responsible user opens an event booking
- **GIVEN** "assistant" is responsible for the event "Laser cutter introduction" that uses "Laser cutter" and does not hold "View bookings"
- **WHEN** "assistant" opens the event's booking
- **THEN** the details are shown
