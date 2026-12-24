## MODIFIED Requirements

### Requirement: Permission check on every access
Every page and action that belongs to a management function SHALL require the matching permission. Anonymous users SHALL be redirected to sign-in; signed-in users without the permission SHALL get the access denied page.

#### Scenario: Missing permission
- **GIVEN** a user who holds every permission but not "Manage opening hours"
- **WHEN** the user opens `/opening-hours`
- **THEN** the access denied page is shown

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


### Requirement: Delete a role
Deleting a role SHALL remove it from all its members. Members SHALL keep the permissions of their other roles. Deleting SHALL be rejected while a resource uses the role for booking access or a role schedule, an option value is restricted to it, or an event that has not ended uses it for registration access or as a completion role; the rejection SHALL name the resources, option values and events.

#### Scenario: Delete role with members
- **GIVEN** role "Student assistant" with two members
- **WHEN** the role is deleted
- **THEN** the role no longer exists and neither member holds it

#### Scenario: Role used by a resource
- **GIVEN** "Laser cutter" is restricted to role "Laser"
- **WHEN** the role "Laser" is deleted
- **THEN** the deletion is rejected with the message that "Laser cutter" uses "Laser"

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

## ADDED Requirements

### Requirement: Role member permission
The permission "Manage role members" SHALL allow adding and removing members of roles; "Manage roles" SHALL allow creating, changing and deleting roles. Roles that hold "Manage roles" when this permission is introduced SHALL also get "Manage role members", also in restored backups made before.

#### Scenario: Existing role managers
- **GIVEN** role "Role managers" holds "Manage roles" before "Manage role members" exists
- **WHEN** Slotter is updated
- **THEN** "Role managers" holds "Manage roles" and "Manage role members"
