# opening-hours Specification

## Purpose

Defines opening hours schedules (weekly windows, validity, exceptions, parent limits) and how effective opening hours are calculated.

## Requirements

### Requirement: Named schedules
The system SHALL store opening hours as named schedules. A schedule name SHALL be non-empty, at most 100 characters and unique (case-insensitive, ignoring surrounding whitespace).

#### Scenario: Create two schedules
- **WHEN** an authorized user creates the schedules "Building" and "Lab"
- **THEN** both schedules exist and are listed

#### Scenario: Duplicate name rejected
- **GIVEN** a schedule named "Lab" exists
- **WHEN** a user saves another schedule named " lab "
- **THEN** the save is rejected with the message that the name is already in use

#### Scenario: Empty name rejected
- **WHEN** a user saves a schedule with an empty or whitespace-only name
- **THEN** the save is rejected with the message that the name is required

### Requirement: Weekly time windows
Each weekday of a schedule SHALL have zero or more time windows with a start and end time of day in minute precision. A window SHALL start before it ends and lie within the day (00:00 to 24:00). Windows of the same weekday SHALL NOT overlap; touching windows (one ends when the next starts) are allowed. A weekday without windows is closed.

#### Scenario: Several windows on one day
- **WHEN** a user sets Monday to 12:30–13:15 and 13:45–18:30
- **THEN** the schedule is open on Mondays from 12:30 to 13:15 and from 13:45 to 18:30 and closed in between

#### Scenario: Weekday without windows is closed
- **GIVEN** a schedule has windows only from Monday to Friday
- **WHEN** the opening hours of a Saturday are requested
- **THEN** the result is closed

#### Scenario: Overlapping windows rejected
- **WHEN** a user saves Tuesday with 09:00–12:00 and 11:30–14:00
- **THEN** the save is rejected with a message naming Tuesday and the overlapping windows

#### Scenario: Start not before end rejected
- **WHEN** a user saves a window 14:00–14:00 or 15:00–13:00
- **THEN** the save is rejected with the message that the start must be before the end

#### Scenario: Window until midnight
- **WHEN** a user saves Friday with 18:00–24:00
- **THEN** the window is accepted and Friday is open until the end of the day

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

### Requirement: Validity period
A schedule SHALL have an optional first valid date and an optional last valid date (both inclusive). If both are set, the first SHALL NOT be after the last. On dates outside the validity period the schedule SHALL be closed, regardless of weekly windows and exceptions.

#### Scenario: Before the validity period
- **GIVEN** a schedule valid from 2027-03-01 to 2027-07-31 with Monday 09:00–17:00
- **WHEN** the opening hours of Monday 2027-02-22 are requested
- **THEN** the result is closed

#### Scenario: Inside the validity period
- **GIVEN** the same schedule
- **WHEN** the opening hours of Monday 2027-03-01 are requested
- **THEN** the result is 09:00–17:00

#### Scenario: Open-ended validity
- **GIVEN** a schedule with only a first valid date 2027-03-01
- **WHEN** the opening hours of any Monday after that date are requested
- **THEN** the weekly windows apply

#### Scenario: Inverted period rejected
- **WHEN** a user saves a first valid date after the last valid date
- **THEN** the save is rejected with the message that the start date must not be after the end date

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

### Requirement: Parent schedule limits a schedule
A schedule SHALL optionally reference one parent schedule. The effective opening hours of a schedule with a parent SHALL be the intersection of its own opening hours and the parent's effective opening hours on the same date. This applies recursively.

#### Scenario: Lab limited by building
- **GIVEN** "Building" is open Monday 07:00–18:00 and "Lab" (parent "Building") has Monday 12:30–18:30
- **WHEN** the effective opening hours of "Lab" on a Monday are requested
- **THEN** the result is 12:30–18:00

#### Scenario: Building holiday closes the lab
- **GIVEN** "Building" has a closed exception "Christmas break" and "Lab" has parent "Building" and no exception
- **WHEN** the effective opening hours of "Lab" on a date in the break are requested
- **THEN** the result is closed

#### Scenario: Window split by parent
- **GIVEN** "Building" is open Monday 07:00–12:00 and 13:00–20:00 and "Lab" (parent "Building") has Monday 10:00–15:00
- **WHEN** the effective opening hours of "Lab" on a Monday are requested
- **THEN** the result is 10:00–12:00 and 13:00–15:00

#### Scenario: Hint when own hours exceed the parent
- **GIVEN** "Building" is open Monday 07:00–18:00
- **WHEN** a user saves "Lab" with parent "Building" and Monday 12:30–18:30
- **THEN** the save succeeds and the user is shown a hint that Monday 18:00–18:30 lies outside the parent's weekly hours

### Requirement: No cyclic parents
The system SHALL reject a parent assignment that would make a schedule its own ancestor, directly or indirectly.

#### Scenario: Self as parent
- **WHEN** a user sets the parent of "Lab" to "Lab"
- **THEN** the save is rejected with the message that a schedule cannot be limited by itself

#### Scenario: Indirect cycle
- **GIVEN** "Lab" has parent "Building"
- **WHEN** a user sets the parent of "Building" to "Lab"
- **THEN** the save is rejected with the message that the parent would create a cycle

### Requirement: Effective opening hours of a date
For a schedule and a date, the system SHALL return the effective open windows (ordered, adjacent windows merged) after validity, exceptions and parent limits, plus the reason of an applying exception.

#### Scenario: Adjacent windows merged
- **GIVEN** a schedule with Monday 09:00–12:00 and 12:00–14:00
- **WHEN** the effective opening hours of a Monday are requested
- **THEN** the result is the single window 09:00–14:00

### Requirement: Check an interval against opening hours
The system SHALL decide whether a time interval (start inclusive, end exclusive, possibly spanning several days) lies completely within the effective opening hours of a schedule.

#### Scenario: Interval inside one window
- **GIVEN** "Lab" is effectively open Monday 12:30–18:00
- **WHEN** the interval Monday 13:00–15:00 is checked
- **THEN** the result is "inside opening hours"

#### Scenario: Interval crossing a closed gap
- **GIVEN** "Lab" is effectively open Monday 12:30–13:15 and 13:45–18:30
- **WHEN** the interval Monday 13:00–14:00 is checked
- **THEN** the result is "outside opening hours"

#### Scenario: Interval across midnight
- **GIVEN** a schedule open Friday 18:00–24:00 and Saturday 00:00–02:00
- **WHEN** the interval Friday 23:00 to Saturday 01:00 is checked
- **THEN** the result is "inside opening hours"

### Requirement: Delete only unused schedules
The system SHALL delete a schedule together with its windows and exceptions only if no other schedule uses it as parent and no resource group or resource override uses it as default or role schedule. Otherwise deletion SHALL be rejected and the dependent schedules, groups and resources named.

#### Scenario: Delete unused schedule
- **GIVEN** "Lab" is not the parent of any schedule and no resource uses it
- **WHEN** an authorized user deletes "Lab" and confirms
- **THEN** "Lab" with its windows and exceptions no longer exists

#### Scenario: Delete parent rejected
- **GIVEN** "Lab" has parent "Building"
- **WHEN** a user deletes "Building"
- **THEN** the deletion is rejected with the message that "Building" limits "Lab"

#### Scenario: Delete schedule used by a resource rejected
- **GIVEN** "Laser cutter" uses "Lab" as default schedule
- **WHEN** a user deletes "Lab"
- **THEN** the deletion is rejected with the message that "Laser cutter" uses "Lab"

#### Scenario: Delete schedule used by a group rejected
- **GIVEN** group "3D printing" uses "Lab" as default schedule
- **WHEN** a user deletes "Lab"
- **THEN** the deletion is rejected with the message that "3D printing" uses "Lab"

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

### Requirement: Schedule colour
A schedule SHALL have an optional colour from the fixed set green, blue, yellow, orange, red and purple. Without a colour the schedule is not highlighted in the calendar.

#### Scenario: Save a colour
- **WHEN** an authorized user saves "Lab" with colour green
- **THEN** "Lab" has colour green

#### Scenario: No colour
- **WHEN** an authorized user saves "Building" without a colour
- **THEN** "Building" has no colour
