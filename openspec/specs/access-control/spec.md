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
A role SHALL be assigned to zero or more users. A user SHALL hold zero or more roles. A user's permissions SHALL be the union of the permissions of all roles they hold, including `Signed-in users`.

#### Scenario: Union of permissions
- **GIVEN** role "A" with "Manage opening hours" and role "B" with "Manage roles"
- **WHEN** a user holds "A" and "B"
- **THEN** the user has both permissions

#### Scenario: No roles
- **GIVEN** `Signed-in users` holds no permission
- **WHEN** a signed-in user holds no other role
- **THEN** the user has no permission

#### Scenario: No assigned role
- **GIVEN** `Signed-in users` holds "Book resources"
- **WHEN** a signed-in user holds no other role
- **THEN** the user has exactly "Book resources"

### Requirement: Permission check on every access
Every page and action that belongs to a management function SHALL require the matching permission. Anonymous users SHALL be redirected to sign-in; signed-in users without the permission SHALL get the access denied page.

#### Scenario: Missing permission
- **GIVEN** a user who holds every permission but not "Manage opening hours"
- **WHEN** the user opens `/opening-hours`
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

### Requirement: Built-in roles
The roles `Administrator` and `Signed-in users` SHALL always exist. Their names SHALL NOT be changed and they SHALL NOT be deleted. `Administrator` SHALL hold every permission of the catalog, including permissions added later; its permissions SHALL NOT be changed. Every signed-in user SHALL hold `Signed-in users`, visitors who are not signed in SHALL NOT; it SHALL start without permissions, its permissions SHALL be changed like those of other roles, and members SHALL NOT be added or removed.

#### Scenario: New permission
- **WHEN** a release adds a permission to the catalog
- **THEN** members of `Administrator` have it without any change to the role

#### Scenario: Delete rejected
- **WHEN** someone tries to delete or rename `Administrator`
- **THEN** the change is rejected

#### Scenario: Book without an assigned role
- **GIVEN** `Signed-in users` holds "Book resources"
- **AND** "Laser cutter" is bookable by all signed-in users
- **AND** "anna" registered a local account and holds no other role
- **WHEN** "anna" books "Laser cutter" for herself
- **THEN** the booking is saved

#### Scenario: Restricted resource stays restricted
- **GIVEN** `Signed-in users` holds "Book resources"
- **AND** "Laser cutter" is restricted to role "Laser"
- **WHEN** "anna", who does not hold "Laser", books "Laser cutter" for herself
- **THEN** the booking is rejected

#### Scenario: New account through OIDC
- **GIVEN** `Signed-in users` holds "View bookings"
- **WHEN** "jdoe" signs in through OIDC for the first time and another account exists
- **THEN** "jdoe" has "View bookings"

#### Scenario: Default without permission
- **WHEN** a new installation is set up or an existing one is updated
- **THEN** `Signed-in users` exists and holds no permission

#### Scenario: Visitor not signed in
- **GIVEN** `Signed-in users` holds "View bookings"
- **WHEN** a visitor who is not signed in opens `/bookings`
- **THEN** the sign-in page is shown

#### Scenario: Changes to the role for signed-in users rejected
- **WHEN** someone tries to delete or rename `Signed-in users`, or to add or remove a member
- **THEN** the change is rejected

### Requirement: At least one administrator
The system SHALL reject removing the last active member of `Administrator` from the role and deleting or deactivating the account of the last active member, so that roles and accounts can always be managed. Deactivated members SHALL NOT count, because only an active administrator can reactivate them.

#### Scenario: Remove last administrator
- **GIVEN** `Administrator` has exactly one member
- **WHEN** that member is removed from the role
- **THEN** the change is rejected with a message that at least one administrator is required

#### Scenario: Delete the last administrator's account
- **GIVEN** `Administrator` has exactly one member
- **WHEN** that member deletes their own account
- **THEN** the deletion is rejected with a message that at least one administrator is required

#### Scenario: Only deactivated administrators would remain
- **GIVEN** `Administrator` has the active member "anna" and the deactivated member "ben"
- **WHEN** "anna" is removed from the role or her account is deleted
- **THEN** the change is rejected with a message that at least one administrator is required

#### Scenario: Remove one of two administrators
- **GIVEN** `Administrator` has two active members
- **WHEN** one of them removes themselves from the role
- **THEN** the change is saved and the user loses all permissions not granted by other roles

### Requirement: Administrator membership changed by administrators only
Creating a role, changing its permissions and deleting it SHALL require "Manage roles"; adding or removing members SHALL require "Manage role members". Either SHALL be allowed only if the user holds every permission the role has (before and after the change). Because `Administrator` holds every permission, only its members SHALL change its members. The check SHALL use the acting user's permissions at the time of the change.

#### Scenario: Role manager adds themselves to Administrator
- **GIVEN** "jdoe" holds "Manage role members" through role "Role managers" and is not an administrator
- **WHEN** "jdoe" adds themselves to `Administrator` or removes an administrator
- **THEN** the change is rejected with a message that the user does not hold all permissions of the role

#### Scenario: Administrator adds an administrator
- **WHEN** a member of `Administrator` adds "anna" to `Administrator`
- **THEN** "anna" holds `Administrator`

#### Scenario: Pass on own permissions
- **GIVEN** "jdoe" holds "Manage role members" and "View event log"
- **WHEN** "jdoe" adds "ben" to role "Log readers" with only "View event log"
- **THEN** "ben" holds "Log readers"

#### Scenario: Grant a permission not held
- **GIVEN** "jdoe" holds "Manage roles" and "Manage role members" but not "Manage opening hours"
- **WHEN** "jdoe" adds "Manage opening hours" to role "Role managers" or adds a member to a role with "Manage opening hours"
- **THEN** the change is rejected and nothing changes

#### Scenario: Delete a role with more permissions
- **GIVEN** role "Staff" has "Manage opening hours" and "jdoe" does not
- **WHEN** "jdoe" deletes "Staff"
- **THEN** the deletion is rejected

#### Scenario: Grant device access
- **GIVEN** "Plotter" is restricted to role "Plotter", "Plotter" holds no permission and "jdoe" holds "Manage role members" but not "Plotter"
- **WHEN** "jdoe" adds themselves to "Plotter"
- **THEN** "jdoe" holds "Plotter"

#### Scenario: Members without member permission
- **GIVEN** "jdoe" holds "Manage roles" but not "Manage role members"
- **WHEN** "jdoe" adds "ben" to a role without permissions
- **THEN** the change is rejected and nothing changes

### Requirement: First account becomes administrator
When a user account is created (local registration or first sign-in through LDAP or OIDC) and no other user account exists, the system SHALL assign `Administrator` to it. Later accounts SHALL get no role.

#### Scenario: First account
- **GIVEN** no user account exists
- **WHEN** "jdoe" signs in through LDAP for the first time
- **THEN** the account "jdoe" is created and holds `Administrator`

#### Scenario: First account through OIDC
- **GIVEN** no user account exists
- **WHEN** "jdoe" signs in through OIDC for the first time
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
Deleting a role SHALL remove it from all its members. Members SHALL keep the permissions of their other roles. Deleting SHALL be rejected while a resource group or resource override uses the role for booking access or a role schedule, an option value is restricted to it, or an event that has not ended uses it for registration access or as a completion role; the rejection SHALL name the groups, resources, option values and events.

#### Scenario: Delete role with members
- **GIVEN** role "Student assistant" with two members
- **WHEN** the role is deleted
- **THEN** the role no longer exists and neither member holds it

#### Scenario: Role used by a resource
- **GIVEN** "Laser cutter" is restricted to role "Laser"
- **WHEN** the role "Laser" is deleted
- **THEN** the deletion is rejected with the message that "Laser cutter" uses "Laser"

#### Scenario: Role used by a group
- **GIVEN** group "Laser cutting" is restricted to role "Laser"
- **WHEN** the role "Laser" is deleted
- **THEN** the deletion is rejected with the message that "Laser cutting" uses "Laser"

#### Scenario: Role used by an option value
- **GIVEN** the value "Resin" of "Material" is restricted to role "Resin trained"
- **WHEN** the role "Resin trained" is deleted
- **THEN** the deletion is rejected with the message that "Material: Resin" uses "Resin trained"

#### Scenario: Role used by an upcoming event
- **GIVEN** "Laser cutter introduction" next Monday has completion role "Laser"
- **WHEN** the role "Laser" is deleted
- **THEN** the deletion is rejected with the message that "Laser cutter introduction" uses "Laser"

#### Scenario: Role used by an ended event
- **GIVEN** an event that ended yesterday had completion role "Laser" and no other use of "Laser" exists
- **WHEN** the role "Laser" is deleted
- **THEN** the role no longer exists and the event no longer has "Laser" as completion role

### Requirement: Return to the requested page after sign-in
After sign-in, the user SHALL be taken to the return URL if it points to a page of the app that the user may open, regardless of `http` or `https`. A return URL that points outside the app (other host, port or path base) or to a page the user may not open SHALL lead to the home page.

#### Scenario: Page of the app
- **GIVEN** an anonymous visitor who opened the booking calendar and was redirected to sign-in
- **WHEN** the visitor signs in
- **THEN** the booking calendar is shown

#### Scenario: Scheme differs behind a proxy
- **GIVEN** the return URL `http://slotter.example.org/calendar` on an instance reached as `https://slotter.example.org/`
- **WHEN** the user signs in
- **THEN** the booking calendar is shown

#### Scenario: Return URL outside the app
- **GIVEN** the return URL `https://other.example.org/` or `https://slotter.example.org///other.example.org/`
- **WHEN** the user signs in
- **THEN** the home page is shown

#### Scenario: Page the user may not open
- **GIVEN** the return URL `/roles`
- **AND** "jdoe" holds no permission
- **WHEN** "jdoe" signs in
- **THEN** the home page is shown

### Requirement: Role member permission
The permission "Manage role members" SHALL allow adding and removing members of roles; "Manage roles" SHALL allow creating, changing and deleting roles. Roles that hold "Manage roles" when this permission is introduced SHALL also get "Manage role members", also in restored backups made before.

#### Scenario: Existing role managers
- **GIVEN** role "Role managers" holds "Manage roles" before "Manage role members" exists
- **WHEN** Slotter is updated
- **THEN** "Role managers" holds "Manage roles" and "Manage role members"
