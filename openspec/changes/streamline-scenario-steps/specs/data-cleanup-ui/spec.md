## MODIFIED Requirements

### Requirement: Data cleanup page
Users with "Clean up data" SHALL see page `/data-cleanup` with one section each for inactive accounts, bookings, events, blocked times and event log entries; accounts and event log only with their further permission (see data-cleanup). Each section SHALL have a cutoff date (default one year before today, latest allowed date as limit), a mode where the section has one, and the number of affected records for the current input. Others SHALL get the access denied page.

#### Scenario: Count follows the cutoff
- **GIVEN** bookings that ended 2 and 3 years ago
- **WHEN** the user sets the bookings cutoff to 30 months ago
- **THEN** the section shows 1 affected booking

#### Scenario: Section needs a further permission
- **GIVEN** a user who holds "Clean up data" but not "View event log"
- **WHEN** the user opens `/data-cleanup`
- **THEN** the event log section is not shown

#### Scenario: No permission
- **GIVEN** a user who holds every permission but not "Clean up data"
- **WHEN** the user opens `/data-cleanup`
- **THEN** the access denied page is shown

### Requirement: Navigation entry
The "Administration" group SHALL contain an entry "Data cleanup" shown only to users with "Clean up data".

#### Scenario: Entry visible
- **GIVEN** a user who holds only "Clean up data"
- **WHEN** the user opens the "Administration" group
- **THEN** the "Data cleanup" entry is shown

### Requirement: Localized cleanup page
All texts of the page SHALL be available in English and German.

#### Scenario: German
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/data-cleanup`
- **THEN** the page title is "Daten aufräumen"
