## MODIFIED Requirements

### Requirement: Default schedule
Every resource SHALL have exactly one default schedule: its group's when it uses the opening hours from its group (see resource-groups, "Group opening hours"), otherwise its own, which is then required.

#### Scenario: Missing schedule
- **WHEN** a resource is saved without a default schedule
- **THEN** the save is rejected with a message at the schedule

#### Scenario: Default schedule from the group
- **GIVEN** group "3D printing" with default schedule "Lab"
- **WHEN** "Prusa MK4" is saved in that group with opening hours from the group and without its own default schedule
- **THEN** the default schedule of "Prusa MK4" is "Lab"

### Requirement: Role schedules
A resource SHALL have zero or more role schedules, each a pair of a role and a schedule, at most one per role; when it uses the opening hours from its group, the group's role schedules apply instead. For a user, the applicable schedules of a resource SHALL be its default schedule plus the applying role schedules of all roles the user holds.

#### Scenario: Role schedule applies to holders
- **GIVEN** "Laser cutter" with default schedule "Lab" and role schedule "Staff" → "Building"
- **WHEN** the applicable schedules for a holder of "Staff" are determined
- **THEN** they are "Lab" and "Building"

#### Scenario: Role schedule does not apply to others
- **GIVEN** the same resource
- **WHEN** the applicable schedules for a user without "Staff" are determined
- **THEN** it is only "Lab"

#### Scenario: Same role twice
- **WHEN** a resource is saved with two role schedules for "Staff"
- **THEN** the save is rejected with the message that the role is used twice

### Requirement: Booking access
A resource SHALL be either bookable by all signed-in users or only by holders of at least one role: by its own access, its group's access, or the group's roles plus its own (see resource-groups, "Group booking access"). Holders of `Administrator` SHALL always have booking access. Saving a resource restricted to roles, or adding roles to its group's, without any role SHALL be rejected.

#### Scenario: Bookable by all
- **GIVEN** "Coffee machine" is bookable by all
- **WHEN** access is checked for any signed-in user
- **THEN** the user may book it

#### Scenario: Restricted to a role
- **GIVEN** "Laser cutter" is restricted to role "Laser"
- **WHEN** access is checked for a user without "Laser"
- **THEN** the result is "no permission for this resource"

#### Scenario: Role granted
- **GIVEN** the same resource
- **WHEN** "jdoe" is added to role "Laser" and access is checked again
- **THEN** "jdoe" may book it without signing in again

#### Scenario: Restricted without role
- **WHEN** a resource restricted to roles is saved without a role
- **THEN** the save is rejected with a message at the access setting

#### Scenario: Group's access for all plus own roles
- **GIVEN** group "Lab" is bookable by all and "Soldering station" in that group adds the role "Staff"
- **WHEN** access is checked for any signed-in user
- **THEN** the user may book it
