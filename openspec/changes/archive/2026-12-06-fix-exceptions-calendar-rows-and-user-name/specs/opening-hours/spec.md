## MODIFIED Requirements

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
- **GIVEN** an exception from 2027-12-23 to 2028-01-06
- **WHEN** a user saves another exception on 2028-01-02
- **THEN** the save is rejected with a message naming the conflicting exception

#### Scenario: Exception outside validity has no effect
- **GIVEN** a schedule valid until 2027-07-31 with an open exception on 2027-08-05
- **WHEN** the opening hours of 2027-08-05 are requested
- **THEN** the result is closed

## ADDED Requirements

### Requirement: Exceptions on the same date
Two exceptions of the same schedule SHALL cover a common date only if both define own windows and no window of one overlaps a window of the other. On such dates their windows SHALL add up and their reasons SHALL be returned comma-separated. A save that violates this SHALL be rejected with a message naming the conflicting exception.

#### Scenario: Two open exceptions on one date
- **GIVEN** exceptions "Team event" on 2026-12-09 with 00:00–00:03 and "Late session" on 2026-12-09 with 23:00–24:00
- **WHEN** the schedule is saved and the opening hours of 2026-12-09 are requested
- **THEN** the save succeeds and the result is 00:00–00:03 and 23:00–24:00 with the reasons "Team event, Late session"

#### Scenario: Overlapping windows on one date rejected
- **GIVEN** an exception "Team event" on 2026-12-09 with 10:00–12:00
- **WHEN** a user saves another exception "Workshop" on 2026-12-09 with 11:00–13:00
- **THEN** the save is rejected with a message naming "Team event"

#### Scenario: Single day inside a date range
- **GIVEN** an exception "Summer" from 2027-08-01 to 2027-08-31 with 10:00–14:00 and an exception "Open day" on 2027-08-15 with 16:00–20:00
- **WHEN** the opening hours of 2027-08-15 are requested
- **THEN** the result is 10:00–14:00 and 16:00–20:00
