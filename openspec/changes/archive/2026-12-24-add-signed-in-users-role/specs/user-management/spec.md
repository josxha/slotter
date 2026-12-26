## MODIFIED Requirements

### Requirement: Role assignment on accounts
The user form SHALL allow assigning and removing roles only to users who hold "Manage roles". Only roles whose permissions the acting user holds SHALL be assignable or removable (`access-control`). `Signed-in users` SHALL NOT be assignable or removable. Role changes SHALL be recorded by the rules of `access-control`.

#### Scenario: Assign role on creation
- **GIVEN** an administrator
- **WHEN** the administrator creates "ben" with role "Student assistant"
- **THEN** "ben" holds "Student assistant" and a "member added" event is recorded

#### Scenario: Without manage roles
- **GIVEN** "hiwi" holds "Manage users" but not "Manage roles"
- **WHEN** "hiwi" creates an account with role "Student assistant"
- **THEN** the role assignment is rejected

#### Scenario: Role for signed-in users not assignable
- **GIVEN** an administrator
- **WHEN** the administrator creates "ben" with role `Signed-in users`
- **THEN** the role assignment is rejected
