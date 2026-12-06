## MODIFIED Requirements

### Requirement: Day navigation
The page SHALL offer previous, next, today and a date picker. In the day view, previous and next SHALL move to the nearest day on which a shown resource is open for any role or has a booking (within one year, else one day). In the week view they SHALL move by one week. The shown date, the view and the selected groups SHALL be part of the URL (`/calendar?date=2026-03-02&view=week&group=1`), so that opening the URL shows the same view.

#### Scenario: Next day
- **GIVEN** the calendar shows Monday 2 March 2026 and resources are open Monday to Friday
- **WHEN** the user selects next day
- **THEN** Tuesday 3 March 2026 is shown and the URL contains `date=2026-03-03`

#### Scenario: Skip the weekend
- **GIVEN** the calendar shows Friday 6 March 2026, the shown resources are closed on the weekend for every role and nothing is booked then
- **WHEN** the user selects next day
- **THEN** Monday 9 March 2026 is shown

#### Scenario: Today on a closed day
- **GIVEN** today is Sunday and nothing is open
- **WHEN** the user selects today
- **THEN** Sunday is shown with "No resource is open on this day."

## ADDED Requirements

### Requirement: Live updates
An open calendar SHALL show changes to bookings, blocked times, resources, opening hours, roles and users made by any user of the instance within a few seconds, without reloading the page. It SHALL also update at least once a minute without changes, so that past time and ended slots stay current.

#### Scenario: Booking by another user
- **GIVEN** "jdoe" has the calendar of Monday open
- **WHEN** "anna" books "Laser cutter" Monday 13:00–14:00
- **THEN** "jdoe" sees "Booked 13:00–14:00" in the row of "Laser cutter" within a few seconds

#### Scenario: Time passes
- **GIVEN** "jdoe" has today's calendar open at 13:00
- **WHEN** it is 13:31
- **THEN** the slot 13:00–13:30 is shaded as past and can no longer be selected
