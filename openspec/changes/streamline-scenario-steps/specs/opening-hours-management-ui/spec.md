## MODIFIED Requirements

### Requirement: Permission to manage opening hours
Only signed-in users with the permission "Manage opening hours" SHALL access `/opening-hours`, `/opening-hours/new` and `/opening-hours/{id}` and change schedules. A user SHALL have this permission if any of their roles holds it.

#### Scenario: Authorized user
- **GIVEN** a user who holds "Manage opening hours"
- **WHEN** the user opens `/opening-hours`
- **THEN** the list of schedules is shown

#### Scenario: Unauthorized user
- **GIVEN** a user who holds every permission but not "Manage opening hours"
- **WHEN** the user opens `/opening-hours`
- **THEN** the access denied page is shown
- **AND** the navigation has no "Opening hours" entry

#### Scenario: Anonymous user
- **WHEN** a visitor who is not signed in opens `/opening-hours`
- **THEN** the sign-in page is shown

### Requirement: List schedules
The management page SHALL list all schedules sorted by name, showing name, parent schedule, validity period and the weekly windows in compact form.

#### Scenario: List shows schedules
- **GIVEN** the schedules "Lab" (parent "Building", valid from 2027-03-01) and "Building"
- **WHEN** an authorized user opens `/opening-hours`
- **THEN** "Building" is listed before "Lab" and "Lab" shows parent "Building" and the validity start

### Requirement: Localized UI
All texts of the opening hours pages, including validation messages, SHALL be available in English and German following the active UI culture. Opening times SHALL be shown in 24-hour format `HH:mm` in every language, with midnight as "00:00"; dates in the culture's short date format.

#### Scenario: German UI
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/opening-hours`
- **THEN** all labels are German

### Requirement: Choose a schedule colour
The schedule form SHALL offer the colour of the schedule, with an empty choice for no colour. The list SHALL show the colour of each schedule. Copying a schedule SHALL copy its colour.

#### Scenario: Colour in the list
- **GIVEN** "Lab" has colour green
- **WHEN** an authorized user opens `/opening-hours`
- **THEN** "Lab" is listed with colour green

#### Scenario: Copy keeps the colour
- **GIVEN** "Lab" has colour green
- **WHEN** the user copies "Lab"
- **THEN** the new form has colour green
