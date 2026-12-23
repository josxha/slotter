# home-page Specification

## Purpose

Home page with actions, announcements and an agenda of the next 4 weeks for signed-in users, and upcoming events for visitors.

## Requirements

### Requirement: Actions on the home page
The home page SHALL show buttons to the main tasks. Signed-in users SHALL see "Book a resource" (only with "Book resources" or "Book for others"), "Booking calendar" and "Events". Visitors who are not signed in SHALL see "Register for an event", which SHALL lead to sign-in and afterwards to `/events`. Visitors SHALL NOT see "Book a resource".

#### Scenario: Visitor
- **WHEN** a visitor who is not signed in selects "Register for an event"
- **THEN** the sign-in page opens and after signing in `/events` is shown

#### Scenario: Without book resources
- **GIVEN** "jdoe" does not hold "Book resources"
- **WHEN** "jdoe" opens `/`
- **THEN** "Book a resource" is not shown

#### Scenario: Visitor without book action
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** "Book a resource" is not shown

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
Open events without free places SHALL be listed as fully booked. A scheduled event the user is responsible for SHALL be listed once, as that event and marked as the user's responsibility, also without used resources, with registration off or restricted to roles, and also when the user is registered for it.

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

### Requirement: Only own bookings in the agenda
The agenda SHALL NOT list bookings of other users, including bookings the user made for them.

#### Scenario: Booking made for another user
- **GIVEN** "assistant" booked "Laser cutter" for "jdoe" tomorrow
- **WHEN** "assistant" opens `/`
- **THEN** the booking is not listed
- **AND** "jdoe" sees it in the agenda

### Requirement: Upcoming events for visitors
For visitors who are not signed in the home page SHALL list the scheduled events of the next 28 days that have not started, have registration on and are open to all signed-in users, with name, time and free places. Events restricted to roles SHALL NOT be listed.

#### Scenario: Restricted event hidden
- **GIVEN** "Open workshop" for all signed-in users and "Staff training" for role "Staff", both next week
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** only "Open workshop" is listed

### Requirement: Localized home page
All texts of the home page SHALL be available in English and German.

#### Scenario: German
- **GIVEN** the UI language is German
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the button "Für eine Veranstaltung anmelden" and the heading "Kommende Veranstaltungen" are shown
