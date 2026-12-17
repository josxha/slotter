## MODIFIED Requirements

### Requirement: Midnight in times
Times SHALL be shown in the time format of the current language; opening times use 24-hour format (see opening-hours-management-ui). Midnight SHALL be shown as "00:00" (English "12:00 AM") also when it is the end of a time window or booking; "24:00" SHALL NOT be shown.

#### Scenario: Opening hours until midnight
- **GIVEN** a schedule open Friday 18:00 until the end of the day
- **WHEN** a German user opens the schedule list
- **THEN** Friday shows "18:00–00:00"

#### Scenario: Booking until midnight
- **GIVEN** a booking Monday 22:00 until the end of the day
- **WHEN** a German user opens the booking
- **THEN** the interval reads "Montag, 4. Januar 2027, 22:00–00:00"

