## MODIFIED Requirements

### Requirement: Editing by user managers
Holders of "Manage users" SHALL edit every attribute of an account in the user form unless the value comes from a directory source. Required attributes SHALL be required in this form.

#### Scenario: Set student number
- **WHEN** an administrator sets "student-number" of "ben" to "12345"
- **THEN** "ben" has the value and an "account changed" event lists "attr:student-number"

