## ADDED Requirements

### Requirement: Actions on the home page
The home page SHALL show buttons to the main tasks. Signed-in users SHALL see "Book a resource" (only with "book resources"), "Booking calendar" and "Events". Visitors who are not signed in SHALL see "Book a resource" and "Register for an event"; both SHALL lead to sign-in and afterwards to `/book` or `/events`.

#### Scenario: Visitor
- **WHEN** a visitor who is not signed in selects "Register for an event"
- **THEN** the sign-in page opens and after signing in `/events` is shown

#### Scenario: Without book resources
- **GIVEN** "jdoe" does not hold "book resources"
- **WHEN** "jdoe" opens the home page
- **THEN** "Book a resource" is not shown

### Requirement: Agenda of the next 4 weeks
For signed-in users the home page SHALL list, grouped by day from today for 28 days, their uncancelled bookings, the events they are registered for and the events they may register for, sorted by start. Registered events SHALL be highlighted. Items that started before today and have not ended SHALL be listed under today. Each item SHALL link to its booking or event. Without items the page SHALL say so.

#### Scenario: Own items
- **GIVEN** "jdoe" has a booking of "Laser cutter" tomorrow 10:00–11:00, is registered for "Laser introduction" in 3 days and may register for "Resin workshop" in 10 days
- **WHEN** "jdoe" opens the home page
- **THEN** the agenda lists the booking under tomorrow, "Laser introduction" highlighted as registered and "Resin workshop" as open for registration

#### Scenario: Outside the period
- **GIVEN** "jdoe" has a booking in 30 days
- **WHEN** "jdoe" opens the home page
- **THEN** the booking is not listed

#### Scenario: Cancelled registration
- **GIVEN** "jdoe" cancelled the registration for "Laser introduction"
- **WHEN** "jdoe" opens the home page
- **THEN** "Laser introduction" is not listed

### Requirement: Upcoming events for visitors
For visitors who are not signed in the home page SHALL list the scheduled events of the next 28 days that have not started, have registration on and are open to all signed-in users, with name, time and free places. Events restricted to roles SHALL NOT be listed.

#### Scenario: Restricted event hidden
- **GIVEN** "Open workshop" for all signed-in users and "Staff training" for role "Staff", both next week
- **WHEN** a visitor opens the home page
- **THEN** only "Open workshop" is listed

### Requirement: Localized home page
All texts of the home page SHALL be available in English and German.

#### Scenario: German
- **WHEN** a visitor with German UI opens the home page
- **THEN** the button "Für eine Veranstaltung anmelden" is shown
