# Spec Delta

## Purpose

Defines user groups and their members. Groups grant booking access to resources and select group-specific opening hours.

## ADDED Requirements

### Requirement: Groups
A group SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively) and an optional description (at most 500 characters). Groups SHALL NOT carry roles or permissions.

#### Scenario: Create a group
- **WHEN** an authorized user saves group "Laser" with description "Introduction to the laser cutter completed"
- **THEN** the group "Laser" exists

#### Scenario: Duplicate name
- **GIVEN** a group "Laser"
- **WHEN** a group "laser" is saved
- **THEN** the save is rejected with the message that the name is already used

### Requirement: Group membership
A user SHALL be a member of any number of groups. Adding an existing member SHALL change nothing. Changes SHALL take effect on the next access check without signing in again.

#### Scenario: Add a member
- **WHEN** an authorized user adds "jdoe" to "Laser"
- **THEN** "jdoe" is a member of "Laser" and may book resources restricted to "Laser"

#### Scenario: Remove a member
- **GIVEN** "jdoe" is a member of "Laser"
- **WHEN** an authorized user removes "jdoe" from "Laser" and confirms
- **THEN** "jdoe" is no member of "Laser" and the next access check for a resource restricted to "Laser" reports "no permission"

### Requirement: Delete only unused groups
A group SHALL be deleted together with its memberships only if no resource uses it for booking access or a group schedule. Otherwise deletion SHALL be rejected and the resources named.

#### Scenario: Delete unused group
- **GIVEN** group "Workshop 2025" used by no resource
- **WHEN** an authorized user deletes it and confirms
- **THEN** the group and its memberships no longer exist

#### Scenario: Group in use
- **GIVEN** "Laser cutter" is restricted to group "Laser"
- **WHEN** a user deletes "Laser"
- **THEN** the deletion is rejected with the message that "Laser cutter" uses "Laser"

### Requirement: Deleting a user removes memberships
Deleting a user account SHALL remove the user's group memberships.

#### Scenario: Account deleted
- **GIVEN** "jdoe" is a member of "Laser"
- **WHEN** the account "jdoe" is deleted
- **THEN** "Laser" no longer lists "jdoe"

### Requirement: Log group changes
The system SHALL write a log entry with acting user and group name when a group is created, renamed or deleted, and with the affected user when a member is added or removed.

#### Scenario: Log member removal
- **WHEN** "admin" removes "jdoe" from "Laser"
- **THEN** a log entry names "admin", "jdoe" and "Laser"
