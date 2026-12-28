# resource-groups Specification

## Purpose

Defines groups that order and filter resources, their deletion, logging and management pages.

## Requirements

### Requirement: Resource group data
A resource group SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively), an optional description (at most 2000 characters) and the booking defaults of its resources (see "Group booking defaults").

#### Scenario: Create a group
- **WHEN** an authorized user saves the group "3D printing"
- **THEN** the group "3D printing" exists

#### Scenario: Duplicate group name
- **GIVEN** a group "3D printing"
- **WHEN** a group " 3d PRINTING " is saved
- **THEN** the save is rejected with the message that the name is already used

### Requirement: Resource belongs to exactly one group
A resource SHALL belong to exactly one group. Saving a resource without a group SHALL be rejected with a message at the group.

#### Scenario: Assign a group
- **WHEN** "Prusa MK4" is saved with group "3D printing"
- **THEN** "Prusa MK4" belongs to "3D printing"

#### Scenario: No group
- **WHEN** "Coffee machine" is saved without a group
- **THEN** the save is rejected with a message at the group

### Requirement: Delete a resource group
An authorized user SHALL delete a group after confirmation. Deleting SHALL be rejected while a resource belongs to the group; the rejection SHALL name the resources.

#### Scenario: Delete unused group
- **GIVEN** the group "Old machines" without resources
- **WHEN** the user deletes it and confirms
- **THEN** the group no longer exists

#### Scenario: Group in use
- **GIVEN** "Prusa MK4" belongs to "3D printing"
- **WHEN** the user deletes "3D printing"
- **THEN** the deletion is rejected with the message that "Prusa MK4" belongs to it

### Requirement: Log group changes
The system SHALL record an event in the event log with acting user and group name when a group is created, changed or deleted.

#### Scenario: Log creation
- **WHEN** a user creates "3D printing"
- **THEN** the event log contains an entry naming the user and "3D printing"

### Requirement: Group pages
Users with "Manage resources" SHALL list groups sorted by name with the number of resources, and create, edit and delete groups. All texts SHALL be available in English and German.

#### Scenario: List groups
- **GIVEN** "Laser cutting" with 1 resource and "3D printing" with 3 resources
- **WHEN** an authorized user opens `/resource-groups`
- **THEN** "3D printing" (3) is listed before "Laser cutting" (1)

### Requirement: Group booking defaults
A group SHALL hold these defaults for its resources: price with unit (default 0 per hour), slot length (default 30 minutes), minimum duration (default empty), end rule (default "within opening hours"), cancellation deadline (default 1440 minutes), booking horizon (default empty), buffer before and after (default 0), booking access (default all signed-in users) and opening hours. The rules of resources apply to each value.

#### Scenario: Defaults of a new group
- **WHEN** an authorized user saves the group "3D printing" with default schedule "Lab" and nothing else
- **THEN** "3D printing" has price 0.00 per hour, slot length 30 minutes, cancellation deadline 1440 minutes, no booking horizon, buffers 0, access for all signed-in users and default schedule "Lab"

#### Scenario: Invalid slot length in a group
- **WHEN** a group is saved with slot length 25 minutes
- **THEN** the save is rejected because 25 does not divide 1440

### Requirement: Group defaults fit its resources
Saving a group SHALL be rejected, naming the resources, if a resource of the group would break a rule of resources with the new defaults and its own overrides.

#### Scenario: Default that breaks a resource
- **GIVEN** "Prusa MK4" in group "3D printing" with slot length 30 minutes overrides the minimum duration with 90 minutes
- **WHEN** the slot length of "3D printing" is changed to 60 minutes
- **THEN** the save is rejected with the message that "Prusa MK4" no longer fits

### Requirement: Group booking access
A group's booking access SHALL be all signed-in users (default) or holders of at least one selected role. Saving a group restricted to roles without any role SHALL be rejected with a message at the access setting.

#### Scenario: Group restricted without role
- **WHEN** a group restricted to roles is saved without a role
- **THEN** the save is rejected with a message at the access setting

### Requirement: Group opening hours
A group SHALL have a default schedule (required) and zero or more role schedules, each a pair of a role and a schedule, at most one per role.

#### Scenario: Group without schedule
- **WHEN** a group is saved without a default schedule
- **THEN** the save is rejected with a message at the schedule

#### Scenario: Same role twice in a group
- **WHEN** a group is saved with two role schedules for "Staff"
- **THEN** the save is rejected with the message that the role is used twice
