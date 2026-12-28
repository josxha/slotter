## MODIFIED Requirements

### Requirement: Calendar page
Signed-in users SHALL have the navigation entry "Calendar" leading to `/calendar`. Users who are not signed in SHALL be sent to sign in. The page SHALL show one day, by default today, or one week, with all single resources and sets as rows sorted by group, then name, and the hours of the day as columns. Members SHALL NOT be shown as rows or offered in the filters.

#### Scenario: Open the calendar
- **GIVEN** "jdoe" holds no permission
- **WHEN** "jdoe" opens `/calendar`
- **THEN** today's calendar with all resources is shown

#### Scenario: Not signed in
- **WHEN** a visitor who is not signed in opens `/calendar`
- **THEN** the sign-in page is shown

#### Scenario: No rows for members
- **GIVEN** the set "Prusa MK4" with the members "Prusa MK4 Left" and "Prusa MK4 Right"
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has rows and "Prusa MK4 Left" and "Prusa MK4 Right" have none

## ADDED Requirements

### Requirement: Blocked members in the rows of their set
A blocked member SHALL be shown on the rows of its set like a block of one instance, with the block's reason and without the member name, because bookings are not bound to a member. A member blocked by overlapping blocks SHALL take one row at a time.

#### Scenario: Member blocked
- **GIVEN** the set "Prusa MK4" with 3 members and a block of the member "Prusa MK4 Right" Monday 13:00–15:00 with reason "Broken nozzle"
- **WHEN** the user opens Monday
- **THEN** one row of "Prusa MK4" shows "Blocked" with "Broken nozzle" and no row or entry names "Prusa MK4 Right"
