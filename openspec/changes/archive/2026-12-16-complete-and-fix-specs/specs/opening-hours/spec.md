## MODIFIED Requirements

### Requirement: Times are local wall-clock times
All times and dates of opening hours SHALL be interpreted as wall-clock times in the single time zone configured for the installation in `OpeningHours:TimeZone` (time zone id, default `Europe/Berlin`); an unknown id SHALL stop the start with an error naming the setting. They SHALL NOT depend on the user's language or browser settings.

#### Scenario: Same hours for all users
- **GIVEN** the installation time zone is Europe/Berlin and the lab opens Monday at 12:30
- **WHEN** a user with German UI and a user with English UI view the opening hours of a Monday
- **THEN** both see 12:30 as opening time

#### Scenario: Daylight saving time change
- **GIVEN** a schedule is open Sundays 10:00–14:00
- **WHEN** the opening hours of the Sunday on which daylight saving time starts are requested
- **THEN** the result is 10:00–14:00 local time

### Requirement: Date exceptions
A schedule SHALL support exceptions for a single date or a date range (inclusive). An exception SHALL have a reason (non-empty, at most 200 characters) and SHALL either close the schedule or define its own time windows (same rules as weekly windows). On dates covered by an exception, the exception's hours SHALL replace the weekly windows.

#### Scenario: Holiday closes the schedule
- **GIVEN** the lab is open Mondays 12:30–18:30 and has a closed exception "Easter Monday" on 2027-03-29
- **WHEN** the opening hours of 2027-03-29 are requested
- **THEN** the result is closed and the reason "Easter Monday" is returned

#### Scenario: Deviating hours on one day
- **GIVEN** the lab is open Fridays 12:30–15:30 and has an exception "Open day" on Friday 2027-05-07 with 10:00–18:00
- **WHEN** the opening hours of 2027-05-07 are requested
- **THEN** the result is 10:00–18:00 and the reason "Open day" is returned

#### Scenario: Exception over a date range
- **GIVEN** a closed exception "Christmas break" from 2027-12-23 to 2028-01-06
- **WHEN** the opening hours of any date in that range are requested
- **THEN** the result is closed

#### Scenario: Exception on a normally closed day
- **GIVEN** the lab is closed on Saturdays and has an exception "Long night" on Saturday 2027-06-12 with 18:00–23:00
- **WHEN** the opening hours of 2027-06-12 are requested
- **THEN** the result is 18:00–23:00

#### Scenario: Overlapping exceptions rejected
- **GIVEN** a closed exception from 2027-12-23 to 2028-01-06
- **WHEN** a user saves another exception on 2028-01-02
- **THEN** the save is rejected with a message naming the conflicting exception

#### Scenario: Exception outside validity has no effect
- **GIVEN** a schedule valid until 2027-07-31 with an open exception on 2027-08-05
- **WHEN** the opening hours of 2027-08-05 are requested
- **THEN** the result is closed

