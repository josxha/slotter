## MODIFIED Requirements

### Requirement: Permission check on every access
Every page and action that belongs to a management function SHALL require the matching permission. Anonymous users SHALL be redirected to sign-in; signed-in users without the permission SHALL get the access denied page.

#### Scenario: Missing permission
- **GIVEN** a user who holds no permission
- **WHEN** the user opens `/roles`
- **THEN** the access denied page is shown
