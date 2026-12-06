## ADDED Requirements

### Requirement: Event bookings on booking pages
Booking lists and the booking details page SHALL show "Event" and the event name for bookings of events; for holders of "Manage events" the name SHALL link to the event. The details page SHALL NOT offer "Cancel" or "Edit" for them.

#### Scenario: My bookings of the responsible user
- **GIVEN** "assistant" is responsible for the event "Laser cutter introduction" that uses "Laser cutter"
- **WHEN** "assistant" opens `/bookings`
- **THEN** the booking of "Laser cutter" shows "Event: Laser cutter introduction" without "Cancel"
