## MODIFIED Requirements

### Requirement: Permission check on every access
Every page and action that belongs to a management function SHALL require the matching permission. Anonymous users SHALL be redirected to sign-in; signed-in users without the permission SHALL get the access denied page.

#### Scenario: Missing permission
- **GIVEN** a user who holds every permission but not "Manage roles"
- **WHEN** the user opens `/roles`
- **THEN** the access denied page is shown

### Requirement: Changes take effect immediately
Changes to a role's permissions, to role assignments and role deletion SHALL apply to the affected users' next page request or render without signing in again.

#### Scenario: Permission removed while signed in
- **GIVEN** a signed-in user who holds the only role with "Manage opening hours"
- **WHEN** that permission is removed from the role and the user then opens `/opening-hours`
- **THEN** the access denied page is shown

#### Scenario: Role granted while signed in
- **GIVEN** a user who holds no permission
- **WHEN** a role with "Manage opening hours" is assigned to the user and the user reloads the page
- **THEN** the navigation shows the opening hours entry and the page opens
