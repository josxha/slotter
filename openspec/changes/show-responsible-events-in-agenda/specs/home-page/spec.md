## MODIFIED Requirements

### Requirement: Agenda of the next 4 weeks
For signed-in users the home page SHALL list, grouped by day from today for 28 days, their uncancelled bookings, the events they are responsible for or registered for and the events open to them that have not started, sorted by start. Registered events SHALL be highlighted. Items that started before today and have not ended SHALL be listed under today. Each item SHALL link to its booking or event. Without items the page SHALL say so.

#### Scenario: Own items
- **GIVEN** "jdoe" has a booking of "Laser cutter" tomorrow 10:00–11:00, is registered for "Laser introduction" in 3 days and may register for "Resin workshop" in 10 days
- **WHEN** "jdoe" opens `/`
- **THEN** the agenda lists the booking under tomorrow, "Laser introduction" highlighted as registered and "Resin workshop" as open for registration

#### Scenario: Outside the period
- **GIVEN** "jdoe" has a booking in 30 days
- **WHEN** "jdoe" opens `/`
- **THEN** the booking is not listed

#### Scenario: Cancelled registration
- **GIVEN** "jdoe" cancelled the registration for "Laser introduction"
- **WHEN** "jdoe" opens `/`
- **THEN** "Laser introduction" is not listed

### Requirement: Events in the agenda
Open events without free places SHALL be listed as fully booked. A scheduled event the user is responsible for SHALL be listed once, as that event and marked as the user's responsibility, also without used resources, with registration off or restricted to roles, and also when the user is registered for it. Bookings that belong to an event SHALL NOT be listed.

#### Scenario: Running or full event
- **GIVEN** "Running workshop" has started and "Full workshop" next week has no free places, "jdoe" is registered for neither
- **WHEN** "jdoe" opens `/`
- **THEN** "Running workshop" is not listed and "Full workshop" is listed as fully booked

#### Scenario: Responsible for an event
- **GIVEN** "assistant" is responsible for "Laser introduction", which uses 2 instances of "Laser cutter"
- **WHEN** "assistant" opens `/`
- **THEN** "Laser introduction" is listed once, as an event "assistant" is responsible for
- **AND** no booking of "Laser cutter" is listed

#### Scenario: Responsible for an event without registration
- **GIVEN** "assistant" is responsible for "Staff meeting", which has registration off and uses no resources
- **WHEN** "assistant" opens `/`
- **THEN** "Staff meeting" is listed as an event "assistant" is responsible for
