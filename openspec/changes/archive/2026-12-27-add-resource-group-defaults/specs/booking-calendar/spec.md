## MODIFIED Requirements

### Requirement: Calendar page
Signed-in users SHALL have the navigation entry "Calendar" leading to `/calendar`. Users who are not signed in SHALL be sent to sign in. The page SHALL show one day, by default today, or one week, with all resources as rows sorted by group, then name, and the hours of the day as columns.

#### Scenario: Open the calendar
- **GIVEN** "jdoe" holds no permission
- **WHEN** "jdoe" opens `/calendar`
- **THEN** today's calendar with all resources is shown

#### Scenario: Not signed in
- **WHEN** a visitor who is not signed in opens `/calendar`
- **THEN** the sign-in page is shown
