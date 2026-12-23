## MODIFIED Requirements

### Requirement: Role assignment on accounts
The user form SHALL allow assigning and removing roles only to users who hold "Manage roles". Only roles the acting user holds SHALL be assignable or removable; members of `Administrator` SHALL assign and remove every role (`access-control`). Role changes SHALL be recorded by the rules of `access-control`.

#### Scenario: Assign role on creation
- **GIVEN** an administrator
- **WHEN** the administrator creates "ben" with role "Student assistant"
- **THEN** "ben" holds "Student assistant" and a "member added" event is recorded

#### Scenario: Without manage roles
- **GIVEN** "hiwi" holds "Manage users" but not "Manage roles"
- **WHEN** "hiwi" creates an account with role "Student assistant"
- **THEN** the role assignment is rejected
