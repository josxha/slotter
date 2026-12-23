## MODIFIED Requirements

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

## ADDED Requirements

### Requirement: Members of device roles
Members of a role that a resource uses for booking access or a role schedule, or to which an option value is restricted, SHALL be added or removed only by users who hold that role or are members of `Administrator`, in addition to holding every permission of the role. Holding the same permissions through other roles SHALL NOT count. The check SHALL use the role's uses at the time of the change.

#### Scenario: Device role held
- **GIVEN** "Laser cutter" is restricted to role "Laser", "Laser" holds no permission and "jdoe" holds "Manage roles" and "Laser"
- **WHEN** "jdoe" adds "ben" to "Laser"
- **THEN** "ben" holds "Laser"

#### Scenario: Device role not held
- **GIVEN** "Plotter" is restricted to role "Plotter", "Plotter" holds no permission and "jdoe" holds "Manage roles" but not "Plotter"
- **WHEN** "jdoe" adds themselves to "Plotter"
- **THEN** the change is rejected with a message that the user does not hold the role

#### Scenario: Administrator adds a member to a device role
- **GIVEN** "Plotter" is restricted to role "Plotter" and has no members
- **WHEN** a member of `Administrator` adds "ben" to "Plotter"
- **THEN** "ben" holds "Plotter"
