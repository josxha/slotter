## MODIFIED Requirements

### Requirement: Navigation entry
The "Administration" section SHALL contain an entry "Data cleanup" shown only to users with "Clean up data".

#### Scenario: Entry visible
- **GIVEN** a user who holds only "Clean up data"
- **WHEN** the user opens `/`
- **THEN** the "Data cleanup" entry is shown
