# resource-management-ui Specification

## Purpose

Defines the pages to manage resources, their access control and navigation entry.

## Requirements

### Requirement: Permission for resource pages
The permission catalog SHALL contain "manage resources" and "book for others" (assigned on the role pages). Only signed-in users holding it SHALL access the resource pages. Anonymous visitors SHALL be redirected to sign-in.

#### Scenario: Unauthorized user
- **GIVEN** a signed-in user without "manage resources"
- **WHEN** the user opens the resource page by URL
- **THEN** the access denied page is shown

#### Scenario: Anonymous visitor
- **WHEN** a visitor who is not signed in opens the resource page by URL
- **THEN** the visitor is redirected to the sign-in page

### Requirement: Navigation entry
The administration navigation SHALL show "Resources" to users with "manage resources".

#### Scenario: Without permission
- **GIVEN** a user whose only permission is "manage roles"
- **WHEN** the user opens any page
- **THEN** the administration navigation shows "Roles" and no "Resources"

### Requirement: Resource list
The resource page SHALL list all resources sorted by name with name, price per hour, number of instances, default schedule and booking access ("all" or the role names).

#### Scenario: List resources
- **GIVEN** "Laser cutter" (5.00, 1, "Lab", role "Laser") and "3D printer" (1.00, 4, "Lab", all)
- **WHEN** an authorized user opens the resource page
- **THEN** "3D printer" is listed before "Laser cutter" with these values

### Requirement: Create and edit a resource
An authorized user SHALL create and edit a resource in one form with all resource data, booking access (all or role selection), self-booking (everyone or selected roles), default schedule, role schedules, end rule, materials and "material required". Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist. The form SHALL warn about self-booking roles without booking access.

#### Scenario: Edit a resource
- **WHEN** the user changes the price of "Laser cutter" to 6.00 and saves
- **THEN** a success message is shown and the list shows 6.00

#### Scenario: Validation error
- **WHEN** the user saves a resource with slot length 25
- **THEN** an error is shown at the slot length and the entered values remain

#### Scenario: Self-booking role without booking access
- **GIVEN** booking access restricted to role "Laser"
- **WHEN** the user selects self-booking role "Staff"
- **THEN** a warning states that "Staff" has no booking access and cannot book

### Requirement: Delete a resource from the UI
Deleting a resource SHALL require confirming a dialog that names the resource.

#### Scenario: Cancel deletion
- **WHEN** the user clicks delete on "Laser cutter" and cancels the dialog
- **THEN** "Laser cutter" still exists

### Requirement: Localized resource pages
All texts of the resource pages SHALL be available in English and German; prices SHALL be shown in the configured currency with the culture's number format.

#### Scenario: German UI
- **GIVEN** the UI language German and currency `EUR`
- **WHEN** the user opens the resource page
- **THEN** all labels are German and 1.5 is shown as "1,50 €"

#### Scenario: Configured currency
- **GIVEN** the setting `App:Currency` is `CHF`
- **WHEN** the user opens the resource page in German
- **THEN** 1.5 is shown as "1,50 CHF" and no amount is converted
