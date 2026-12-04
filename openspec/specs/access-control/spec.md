# access-control Specification

## Purpose

Decides which management functions a user may use, based on roles that bundle permissions and are assigned to users.

## Requirements

### Requirement: Permission catalog
The system SHALL define a fixed list of permissions, one per management function, each with a localized name and description. Each capability that adds a management function SHALL define its permission in its own spec. Permissions SHALL NOT be created or deleted at runtime.

#### Scenario: Catalog lists permissions
- **WHEN** an authorized user opens the permission selection of a role
- **THEN** every permission defined by the specs is offered, each with a description, and no other

### Requirement: Roles
A role SHALL have a unique name (case-insensitive, 1–64 characters after trimming) and a set of zero or more permissions from the catalog.

#### Scenario: Create a role
- **WHEN** a role "Student assistant" with permission "manage opening hours" is created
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
- **GIVEN** role "A" with "manage opening hours" and role "B" with "manage roles"
- **WHEN** a user holds "A" and "B"
- **THEN** the user has both permissions

#### Scenario: No roles
- **WHEN** a signed-in user holds no role
- **THEN** the user has no permission

### Requirement: Permission check on every access
Every page and action that belongs to a management function SHALL require the matching permission. Anonymous users SHALL be redirected to sign-in; signed-in users without the permission SHALL get the access denied page.

#### Scenario: Missing permission
- **GIVEN** a signed-in user without "manage roles"
- **WHEN** the user opens the role management page by URL
- **THEN** the access denied page is shown

### Requirement: Changes take effect immediately
Changes to a role's permissions, to role assignments and role deletion SHALL apply to the affected users' next page request or render without signing in again.

#### Scenario: Permission removed while signed in
- **GIVEN** a signed-in user who holds the only role with "manage opening hours"
- **WHEN** that permission is removed from the role and the user then opens the opening hours page
- **THEN** the access denied page is shown

#### Scenario: Role granted while signed in
- **GIVEN** a signed-in user without roles
- **WHEN** a role with "manage opening hours" is assigned to the user and the user reloads the page
- **THEN** the navigation shows the opening hours entry and the page opens

### Requirement: Built-in administrator role
A role `Administrator` SHALL always exist and SHALL hold every permission of the catalog, including permissions added later. Its name and permissions SHALL NOT be changed and it SHALL NOT be deleted.

#### Scenario: New permission
- **WHEN** a release adds a permission to the catalog
- **THEN** members of `Administrator` have it without any change to the role

#### Scenario: Delete rejected
- **WHEN** someone tries to delete or rename `Administrator`
- **THEN** the change is rejected

### Requirement: At least one administrator
The system SHALL reject removing the last member of `Administrator`, so that roles can always be managed.

#### Scenario: Remove last administrator
- **GIVEN** `Administrator` has exactly one member
- **WHEN** that member is removed from the role
- **THEN** the change is rejected with a message that at least one administrator is required

#### Scenario: Delete the last administrator's account
- **GIVEN** `Administrator` has exactly one member
- **WHEN** that member deletes their own account
- **THEN** the deletion is rejected with a message that at least one administrator is required

#### Scenario: Remove one of two administrators
- **GIVEN** `Administrator` has two members
- **WHEN** one of them removes themselves from the role
- **THEN** the change is saved and the user loses all permissions not granted by other roles

### Requirement: Administrator membership changed by administrators only
Only members of `Administrator` SHALL add or remove members of `Administrator`. Users who hold "manage roles" through another role SHALL manage all other roles and MAY grant themselves any catalog permission, but SHALL NOT gain membership of `Administrator`.

#### Scenario: Role manager adds themselves to Administrator
- **GIVEN** "jdoe" holds "manage roles" through role "Role managers" and is not an administrator
- **WHEN** "jdoe" adds themselves to `Administrator` or removes an administrator
- **THEN** the change is rejected with a message that only administrators can change the members of `Administrator`

#### Scenario: Administrator adds an administrator
- **WHEN** a member of `Administrator` adds "anna" to `Administrator`
- **THEN** "anna" holds `Administrator`

### Requirement: First account becomes administrator
When a user account is created (local registration or first sign-in through LDAP) and no other user account exists, the system SHALL assign `Administrator` to it. Later accounts SHALL get no role.

#### Scenario: First account
- **GIVEN** no user account exists
- **WHEN** "jdoe" signs in through LDAP for the first time
- **THEN** the account "jdoe" is created and holds `Administrator`

#### Scenario: Concurrent first accounts
- **GIVEN** no user account exists
- **WHEN** several accounts are created at the same time
- **THEN** exactly one of them holds `Administrator`

#### Scenario: Second account
- **GIVEN** one user account exists
- **WHEN** "anna" registers a local account
- **THEN** "anna" holds no role

#### Scenario: Existing installation
- **GIVEN** accounts exist and none holds `Administrator`
- **WHEN** a new account is created
- **THEN** the new account holds no role

### Requirement: Delete a role
Deleting a role SHALL remove it from all its members. Members SHALL keep the permissions of their other roles. Deleting SHALL be rejected while a resource uses the role for booking access, self-booking or a role schedule; the rejection SHALL name the resources.

#### Scenario: Delete role with members
- **GIVEN** role "Student assistant" with two members
- **WHEN** the role is deleted
- **THEN** the role no longer exists and neither member holds it

#### Scenario: Role used by a resource
- **GIVEN** "Laser cutter" is restricted to role "Laser"
- **WHEN** the role "Laser" is deleted
- **THEN** the deletion is rejected with the message that "Laser cutter" uses "Laser"
