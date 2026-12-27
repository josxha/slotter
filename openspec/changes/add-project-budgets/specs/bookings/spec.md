## MODIFIED Requirements

### Requirement: Payment status
A booking with a total above 0 SHALL be "not paid" until a holder of "Book for others" marks it "paid" (and back) or it is charged to a project ("paid via <project>", see projects). Each change SHALL be kept with status, time and acting user, in the history and as "booking payment changed" in the event log. The system SHALL NOT collect payments. Bookings with total 0 SHALL have no payment status. Cancelling a booking or changing it apart from its project SHALL NOT change its payment status.

#### Scenario: Paid at the desk
- **GIVEN** "jdoe" has a booking of "Laser cutter" with total 12.00
- **WHEN** "assistant" holds "Book for others" and marks it as paid
- **THEN** the booking shows "paid" with the time and "assistant"

#### Scenario: Without permission
- **GIVEN** "jdoe" holds "Book resources" and has a booking with total 12.00
- **WHEN** "jdoe" tries to mark it as paid
- **THEN** the change is rejected and the booking stays "not paid"

#### Scenario: Free booking
- **GIVEN** a booking with total 0.00
- **WHEN** "assistant" opens its details page
- **THEN** no payment status is shown

#### Scenario: Charged booking
- **GIVEN** "jdoe" has a booking with total 12.00 charged to "Drone prototype"
- **WHEN** "assistant" opens its details page
- **THEN** the details page shows "paid via Drone prototype" and offers no "Mark as not paid"

### Requirement: Bookings of events
A booking of an event SHALL have one resource, the event period, a link to the event and no user. It SHALL be checked against blocks and bookings of other events (see events, "Resources must be available") and, for the responsible user, for access, self-booking and opening hours, not for slots, minimum duration or options. Its price SHALL be 0 unless its event is on a project. It SHALL change only through its event, with history entries, and SHALL NOT be recorded as booking events.

#### Scenario: Cancel an event booking directly
- **GIVEN** the event "Laser cutter introduction" uses "Laser cutter" with responsible "assistant"
- **WHEN** "assistant" tries to cancel the booking from the booking pages
- **THEN** the cancellation is rejected with "this booking belongs to an event"

#### Scenario: Event moved
- **GIVEN** the same event Monday 09:45–11:15
- **WHEN** an authorized user tries to move the event to Tuesday 09:45–11:15
- **THEN** its booking keeps the interval Monday 09:45–11:15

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
