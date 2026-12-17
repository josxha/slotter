# resource-groups Specification

## Purpose

Defines groups that order and filter resources, their deletion, logging and management pages.

## Requirements

### Requirement: Resource group data
A resource group SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively) and an optional description (at most 2000 characters).

#### Scenario: Create a group
- **WHEN** an authorized user saves the group "3D printing"
- **THEN** the group "3D printing" exists

#### Scenario: Duplicate group name
- **GIVEN** a group "3D printing"
- **WHEN** a group " 3d PRINTING " is saved
- **THEN** the save is rejected with the message that the name is already used

### Requirement: Resource belongs to at most one group
A resource SHALL belong to no group or to exactly one group. Groups SHALL NOT affect booking access, opening hours, options or prices.

#### Scenario: Assign a group
- **WHEN** "Prusa MK4" is saved with group "3D printing"
- **THEN** "Prusa MK4" belongs to "3D printing"

#### Scenario: No group
- **WHEN** "Coffee machine" is saved without a group
- **THEN** "Coffee machine" belongs to no group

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
