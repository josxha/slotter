## MODIFIED Requirements

### Requirement: Event bookings on booking pages
Booking lists and the booking details page SHALL show "Event" and the event name in place of the user the booking is for for bookings of events; for holders of "Manage events" the name SHALL link to the event. "My bookings" SHALL NOT list bookings of events. The details page SHALL NOT offer "Cancel" or "Edit" for them.

#### Scenario: My bookings of the responsible user
- **GIVEN** "assistant" is responsible for the event "Laser cutter introduction" that uses "Laser cutter"
- **WHEN** "assistant" opens `/bookings`
- **THEN** no booking of "Laser cutter" is listed

#### Scenario: Event booking in all bookings
- **GIVEN** "desk" holds "View bookings" and the event "Laser cutter introduction" uses "Laser cutter"
- **WHEN** "desk" opens "All bookings"
- **THEN** the booking of "Laser cutter" shows "Event: Laser cutter introduction" and no user

#### Scenario: Details of an event booking
- **GIVEN** "desk" holds "View bookings" and the event "Laser cutter introduction" uses "Laser cutter"
- **WHEN** "desk" opens the details page of the event's booking
- **THEN** the page shows "Event: Laser cutter introduction" without "Cancel" or "Edit"
