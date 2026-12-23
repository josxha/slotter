## ADDED Requirements

### Requirement: Event bookings on the event page
The event page SHALL list the event's bookings by resource, each linking to its details page, for users who may open them (see bookings, "View bookings permission"). Others SHALL NOT see the list.

#### Scenario: Responsible user opens the booking
- **GIVEN** "assistant" is responsible for the event "Laser cutter introduction" that uses "Laser cutter" and does not hold "View bookings"
- **WHEN** "assistant" selects "Laser cutter" under "Bookings" on the event page
- **THEN** the details page of the event's booking is shown

#### Scenario: Participant sees no bookings
- **GIVEN** "jdoe" is registered for the event "Laser cutter introduction" that uses "Laser cutter"
- **WHEN** "jdoe" opens the event page
- **THEN** no list "Bookings" is shown
