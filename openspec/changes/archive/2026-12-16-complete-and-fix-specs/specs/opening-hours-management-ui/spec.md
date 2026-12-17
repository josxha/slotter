## MODIFIED Requirements

### Requirement: Permission to manage opening hours
Only signed-in users with the permission "Manage opening hours" SHALL access `/opening-hours`, `/opening-hours/new` and `/opening-hours/{id}` and change schedules. A user SHALL have this permission if any of their roles holds it.

#### Scenario: Authorized user
- **GIVEN** a user who holds a role with the permission "Manage opening hours"
- **WHEN** the user signs in and opens the opening hours page
- **THEN** the list of schedules is shown

#### Scenario: Unauthorized user
- **GIVEN** a signed-in user without the permission
- **WHEN** the user opens the opening hours page by URL
- **THEN** the access denied page is shown and the navigation shows no opening hours entry

#### Scenario: Anonymous user
- **WHEN** a visitor who is not signed in opens the opening hours page by URL
- **THEN** the visitor is redirected to the sign-in page

### Requirement: Localized UI
All texts of the opening hours pages, including validation messages, SHALL be available in English and German following the active UI culture. Opening times SHALL be shown in 24-hour format `HH:mm` in every language, with midnight as "00:00"; dates in the culture's short date format.

#### Scenario: German UI
- **GIVEN** the UI culture is German
- **WHEN** an authorized user opens the opening hours page
- **THEN** all labels, buttons and messages are German

