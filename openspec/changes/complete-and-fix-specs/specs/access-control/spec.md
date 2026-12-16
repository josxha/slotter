## MODIFIED Requirements

### Requirement: Roles
A role SHALL have a unique name (case-insensitive, 1–64 characters after trimming) and a set of zero or more permissions from the catalog.

#### Scenario: Create a role
- **WHEN** a role "Student assistant" with permission "Manage opening hours" is created
- **THEN** the role exists with exactly that permission

#### Scenario: Duplicate name rejected
- **GIVEN** a role "Student assistant"
- **WHEN** a role "student assistant" is created or another role is renamed to it
- **THEN** the change is rejected with a message that the name is already in use

#### Scenario: Empty name rejected
- **WHEN** a role is saved with a name that is empty or only whitespace
- **THEN** the change is rejected with a message that the name is required

### Requirement: Role assignment
A role SHALL be assigned to zero or more users. A user SHALL hold zero or more roles. A user's permissions SHALL be the union of the permissions of all roles they hold.

#### Scenario: Union of permissions
- **GIVEN** role "A" with "Manage opening hours" and role "B" with "Manage roles"
- **WHEN** a user holds "A" and "B"
- **THEN** the user has both permissions

#### Scenario: No roles
- **WHEN** a signed-in user holds no role
- **THEN** the user has no permission

### Requirement: Permission check on every access
Every page and action that belongs to a management function SHALL require the matching permission. Anonymous users SHALL be redirected to sign-in; signed-in users without the permission SHALL get the access denied page.

#### Scenario: Missing permission
- **GIVEN** a signed-in user without "Manage roles"
- **WHEN** the user opens the role management page by URL
- **THEN** the access denied page is shown

### Requirement: Changes take effect immediately
Changes to a role's permissions, to role assignments and role deletion SHALL apply to the affected users' next page request or render without signing in again.

#### Scenario: Permission removed while signed in
- **GIVEN** a signed-in user who holds the only role with "Manage opening hours"
- **WHEN** that permission is removed from the role and the user then opens the opening hours page
- **THEN** the access denied page is shown

#### Scenario: Role granted while signed in
- **GIVEN** a signed-in user without roles
- **WHEN** a role with "Manage opening hours" is assigned to the user and the user reloads the page
- **THEN** the navigation shows the opening hours entry and the page opens

### Requirement: Administrator membership changed by administrators only
A user SHALL create a role, change a role's permissions, delete a role, add a member to a role, or remove a member from a role only if the user holds every permission the role has (before and after the change). Because `Administrator` holds every permission, only members of `Administrator` SHALL add or remove its members. The check SHALL use the acting user's permissions at the time of the change.

#### Scenario: Role manager adds themselves to Administrator
- **GIVEN** "jdoe" holds "Manage roles" through role "Role managers" and is not an administrator
- **WHEN** "jdoe" adds themselves to `Administrator` or removes an administrator
- **THEN** the change is rejected with a message that the user does not hold all permissions of the role

#### Scenario: Administrator adds an administrator
- **WHEN** a member of `Administrator` adds "anna" to `Administrator`
- **THEN** "anna" holds `Administrator`

#### Scenario: Pass on own permissions
- **GIVEN** "jdoe" holds "Manage roles" and "View event log"
- **WHEN** "jdoe" adds "ben" to role "Log readers" with only "View event log"
- **THEN** "ben" holds "Log readers"

#### Scenario: Grant a permission not held
- **GIVEN** "jdoe" holds "Manage roles" but not "Manage opening hours"
- **WHEN** "jdoe" adds "Manage opening hours" to role "Role managers" or adds a member to a role with "Manage opening hours"
- **THEN** the change is rejected and nothing changes

#### Scenario: Delete a role with more permissions
- **GIVEN** role "Staff" has "Manage opening hours" and "jdoe" does not
- **WHEN** "jdoe" deletes "Staff"
- **THEN** the deletion is rejected

