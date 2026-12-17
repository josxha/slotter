## MODIFIED Requirements

### Requirement: User list
Users with "Manage users" SHALL see page `/users` listing accounts sorted by user name with user name, full name, email, login method, status, roles and last activity (date, or "never"), 50 per page, and a search over user name, email and full name (case-insensitive, as the role member search). The page SHALL require the permission; others get the access denied page.

#### Scenario: Search
- **GIVEN** accounts "jdoe" (Jane Doe) and "ben"
- **WHEN** the user searches "jane"
- **THEN** only "jdoe" is listed

#### Scenario: No permission
- **GIVEN** a user who holds every permission but not "Manage users"
- **WHEN** the user opens `/users`
- **THEN** the access denied page is shown

### Requirement: Navigation entry
The "Administration" group SHALL contain an entry "Users" shown only to users with "Manage users".

#### Scenario: Entry visible
- **GIVEN** a user who holds only "Manage users"
- **WHEN** the user opens the "Administration" group
- **THEN** the "Users" entry is shown

### Requirement: Localized user pages
All texts of the user pages, including login method names, hints, dialogs and messages, SHALL be available in English and German following the active UI culture.

#### Scenario: German UI
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/users`
- **THEN** all labels are German
