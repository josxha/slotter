## MODIFIED Requirements

### Requirement: Actions on the home page
The home page SHALL show buttons to the main tasks. Signed-in users SHALL see "Book a resource" (only with "Book resources" or "Book for others"), "Booking calendar" and "Events". Visitors who are not signed in SHALL see "Book a resource" and "Register for an event"; both SHALL lead to sign-in and afterwards to `/book` or `/events`.

#### Scenario: Visitor
- **WHEN** a visitor who is not signed in selects "Register for an event"
- **THEN** the sign-in page opens and after signing in `/events` is shown

#### Scenario: Without book resources
- **GIVEN** "jdoe" does not hold "Book resources"
- **WHEN** "jdoe" opens `/`
- **THEN** "Book a resource" is not shown
