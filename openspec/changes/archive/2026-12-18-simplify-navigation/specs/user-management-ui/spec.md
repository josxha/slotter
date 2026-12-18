## MODIFIED Requirements

### Requirement: Navigation entry
Under the heading "Users and roles", the navigation SHALL show an entry "Users" shown only to users with "Manage users".

#### Scenario: Entry visible
- **GIVEN** a user who holds only "Manage users"
- **WHEN** the user opens `/`
- **THEN** the "Users" entry is shown
