## MODIFIED Requirements

### Requirement: Resource belongs to at most one group
A resource SHALL belong to no group or to exactly one group. Groups SHALL NOT affect options or prices. A group's booking access and opening hours SHALL apply to its resources as defined in "Group booking access" and "Group opening hours"; its booking fields as defined in booking-fields.

#### Scenario: Assign a group
- **WHEN** "Prusa MK4" is saved with group "3D printing"
- **THEN** "Prusa MK4" belongs to "3D printing"

#### Scenario: No group
- **WHEN** "Coffee machine" is saved without a group
- **THEN** "Coffee machine" belongs to no group

## ADDED Requirements

### Requirement: Group booking access
A group SHALL have no booking access setting (default), access for all signed-in users, or access restricted to at least one selected role. A resource in a group with access set SHALL either use the group's access ("from group", default for new resources), add its own roles to it ("group plus own roles") or use only its own access ("own"). Other resources SHALL use their own access.

#### Scenario: Access from the group
- **GIVEN** group "Laser cutting" is restricted to role "Laser" and "Laser cutter" in that group uses the access from the group
- **WHEN** access is checked for a user without "Laser"
- **THEN** the result is "no permission for this resource"

#### Scenario: Group plus own roles
- **GIVEN** group "Laser cutting" is restricted to role "Laser" and "Laser cutter" in that group adds the role "Staff"
- **WHEN** access is checked for a holder of "Staff" without "Laser"
- **THEN** the user may book it

#### Scenario: Own access
- **GIVEN** group "Laser cutting" is restricted to role "Laser" and "Laser cutter" in that group is bookable by all with its own access
- **WHEN** access is checked for any signed-in user
- **THEN** the user may book it

#### Scenario: Group without access setting
- **GIVEN** group "Laser cutting" has no access setting and "Laser cutter" in that group is restricted to role "Laser"
- **WHEN** access is checked for a user without "Laser"
- **THEN** the result is "no permission for this resource"

### Requirement: Group opening hours
A group SHALL have no opening hours (default) or a default schedule with zero or more role schedules, at most one per role. A resource in a group with opening hours SHALL either use them ("from group", default for new resources) or use only its own default schedule and role schedules ("own"). Schedules of group and resource SHALL NOT be combined. The end rule SHALL stay a setting of the resource.

#### Scenario: Opening hours from the group
- **GIVEN** group "3D printing" with default schedule "Lab" and role schedule "Staff" → "Building"; "Prusa MK4" in that group uses the opening hours from the group
- **WHEN** the applicable schedules of "Prusa MK4" for a holder of "Staff" are determined
- **THEN** they are "Lab" and "Building"

#### Scenario: Own opening hours
- **GIVEN** the same group; "Prusa MK4" in that group uses its own default schedule "Workshop" without role schedules
- **WHEN** the applicable schedules of "Prusa MK4" for a holder of "Staff" are determined
- **THEN** it is only "Workshop"

#### Scenario: Same role twice in a group
- **WHEN** a group is saved with two role schedules for "Staff"
- **THEN** the save is rejected with the message that the role is used twice

### Requirement: Group settings in use
Removing the booking access setting or the opening hours from a group SHALL be rejected while a resource of the group uses them; the rejection SHALL name the resources. Saving a resource that uses a setting from a group that does not have it SHALL be rejected with a message at that setting.

#### Scenario: Remove opening hours in use
- **GIVEN** "Prusa MK4" uses the opening hours from group "3D printing"
- **WHEN** the opening hours are removed from "3D printing" and the group is saved
- **THEN** the save is rejected with the message that "Prusa MK4" uses them

#### Scenario: Group lacks the setting
- **GIVEN** group "Old machines" without opening hours
- **WHEN** a resource in "Old machines" that uses the opening hours from the group is saved
- **THEN** the save is rejected with a message at the opening hours
