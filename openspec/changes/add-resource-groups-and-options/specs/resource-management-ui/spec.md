# Spec Delta

## MODIFIED Requirements

### Requirement: Permission for resource pages
The permission catalog SHALL contain "manage resources". Only signed-in users holding it SHALL access the resource, group and option pages. Anonymous visitors SHALL be redirected to sign-in.

#### Scenario: Unauthorized user
- **GIVEN** a signed-in user without "manage resources"
- **WHEN** the user opens the resource, group or option page by URL
- **THEN** the access denied page is shown

#### Scenario: Anonymous visitor
- **WHEN** a visitor who is not signed in opens the resource page by URL
- **THEN** the visitor is redirected to the sign-in page

### Requirement: Navigation entry
The administration navigation SHALL show "Resources", "Resource groups" and "Options" to users with "manage resources".

#### Scenario: Without permission
- **GIVEN** a user whose only permission is "manage roles"
- **WHEN** the user opens any page
- **THEN** the administration navigation shows "Roles" and none of the resource entries

### Requirement: Resource list
The resource page SHALL list all resources sorted by group name (resources without group last), then by name, with name, group, price per hour, number of instances, default schedule and booking access ("all" or the role names). The list SHALL be filterable by group.

#### Scenario: List resources
- **GIVEN** "Laser cutter" (group "Laser cutting", 5.00, 1, "Lab", role "Laser"), "Prusa MK4" (group "3D printing", 1.00, 4, "Lab", all) and "Coffee machine" (no group)
- **WHEN** an authorized user opens the resource page
- **THEN** the order is "Prusa MK4", "Laser cutter", "Coffee machine" with these values

#### Scenario: Filter by group
- **WHEN** the user filters by "3D printing"
- **THEN** only resources of "3D printing" are listed

## ADDED Requirements

### Requirement: Resource form
An authorized user SHALL create and edit a resource in one form with all resource data, group, booking access (all or role selection), default schedule, role schedules, end rule and assigned options with their "required" flag. Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

#### Scenario: Edit a resource
- **WHEN** the user changes the price of "Laser cutter" to 6.00 and saves
- **THEN** a success message is shown and the list shows 6.00

#### Scenario: Validation error
- **WHEN** the user saves a resource with slot length 25
- **THEN** an error is shown at the slot length and the entered values remain

#### Scenario: Assign an option
- **WHEN** the user assigns "Material" as required to "Prusa MK4" and saves
- **THEN** "Prusa MK4" uses "Material" as required option

## REMOVED Requirements

### Requirement: Create and edit a resource
**Reason**: Replaced by "Resource form": group and options instead of materials, no self-booking setting.
**Migration**: None; the form changes with the update.
