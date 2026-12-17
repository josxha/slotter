## MODIFIED Requirements

### Requirement: Navigation entry
The "Administration" section SHALL contain an entry "Users" shown only to users with "Manage users".

#### Scenario: Entry visible
- **GIVEN** a user who holds only "Manage users"
- **WHEN** the user opens `/`
- **THEN** the "Users" entry is shown
