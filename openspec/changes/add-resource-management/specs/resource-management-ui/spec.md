# Spec Delta

## Purpose

Defines the pages to manage resources and groups, their access control and navigation entries.

## ADDED Requirements

### Requirement: Permissions for resource and group pages
The permission catalog SHALL contain "manage resources" and "manage groups". Only signed-in users holding "manage resources" SHALL access the resource pages, only users holding "manage groups" the group pages. Anonymous visitors SHALL be redirected to sign-in.

#### Scenario: Unauthorized user
- **GIVEN** a signed-in user without "manage groups"
- **WHEN** the user opens the group page by URL
- **THEN** the access denied page is shown

#### Scenario: Anonymous visitor
- **WHEN** a visitor who is not signed in opens the resource page by URL
- **THEN** the visitor is redirected to the sign-in page

### Requirement: Navigation entries
The administration navigation SHALL show "Resources" to users with "manage resources" and "Groups" to users with "manage groups".

#### Scenario: Only groups
- **GIVEN** a user whose only permission is "manage groups"
- **WHEN** the user opens any page
- **THEN** the administration navigation shows "Groups" and no "Resources"

### Requirement: Resource list
The resource page SHALL list all resources sorted by name with name, price per hour, number of instances, default schedule and booking access ("all" or the group names).

#### Scenario: List resources
- **GIVEN** "Laser cutter" (5.00, 1, "Lab", group "Laser") and "3D printer" (1.00, 4, "Lab", all)
- **WHEN** an authorized user opens the resource page
- **THEN** "3D printer" is listed before "Laser cutter" with these values

### Requirement: Create and edit a resource
An authorized user SHALL create and edit a resource in one form with all resource data, booking access (all or group selection), default schedule, group schedules, end rule, materials and "material required". Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

#### Scenario: Edit a resource
- **WHEN** the user changes the price of "Laser cutter" to 6.00 and saves
- **THEN** a success message is shown and the list shows 6.00

#### Scenario: Validation error
- **WHEN** the user saves a resource with slot length 25
- **THEN** an error is shown at the slot length and the entered values remain

### Requirement: Delete a resource from the UI
Deleting a resource SHALL require confirming a dialog that names the resource.

#### Scenario: Cancel deletion
- **WHEN** the user clicks delete on "Laser cutter" and cancels the dialog
- **THEN** "Laser cutter" still exists

### Requirement: Group list
The group page SHALL list all groups sorted by name with name, description and number of members.

#### Scenario: List groups
- **GIVEN** "Laser" with 3 members
- **WHEN** an authorized user opens the group page
- **THEN** "Laser" is listed with 3 members

### Requirement: Create and edit a group with members
The group form SHALL edit name and description, list the members (user name, full name, email) and add users found by a search over user name, first name, last name and email (first and last name together, case-insensitive including umlauts). The search SHALL exclude current members. Removing a member SHALL require confirming a dialog that names the user and the group.

#### Scenario: Add member by full name
- **GIVEN** user "jdoe" with name "Jane Doe"
- **WHEN** the user searches "jane doe" in group "Laser" and selects the result
- **THEN** "jdoe" is a member of "Laser" and a success message is shown

#### Scenario: Cancel removal
- **WHEN** the user removes "jdoe" from "Laser" and cancels the dialog
- **THEN** "jdoe" is still a member

### Requirement: Delete a group from the UI
Deleting a group SHALL require confirming a dialog that names the group. A rejection because the group is in use SHALL be shown with the names of the resources.

#### Scenario: Group in use
- **GIVEN** "Laser cutter" is restricted to "Laser"
- **WHEN** the user deletes "Laser" and confirms
- **THEN** an error names "Laser cutter" and "Laser" still exists

### Requirement: Localized resource and group pages
All texts of the resource and group pages SHALL be available in English and German; prices SHALL be shown in the culture's currency format.

#### Scenario: German UI
- **GIVEN** the UI language German
- **WHEN** the user opens the resource page
- **THEN** all labels are German and 1.5 is shown as "1,50 €"
