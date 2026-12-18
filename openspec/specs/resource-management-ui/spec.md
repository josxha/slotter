# resource-management-ui Specification

## Purpose

Defines the pages to manage resources, their access control and navigation entry.

## Requirements

### Requirement: Permission for resource pages
The permission catalog SHALL contain "Manage resources". Only signed-in users holding it SHALL access the resource pages (`/resources`), group pages (`/resource-groups`) and option pages (`/resource-options`), each with `/new` and `/{id}`. Anonymous visitors SHALL be redirected to sign-in.

#### Scenario: Unauthorized user
- **GIVEN** a user who holds every permission but not "Manage resources"
- **WHEN** the user opens `/resources`, `/resource-groups` or `/resource-options`
- **THEN** the access denied page is shown

#### Scenario: Anonymous visitor
- **WHEN** a visitor who is not signed in opens `/resources`
- **THEN** the sign-in page is shown

### Requirement: Navigation entry
The administration navigation SHALL show "Resources", "Resource groups" and "Options" to users with "Manage resources".

#### Scenario: Without permission
- **GIVEN** a user who holds only "Manage roles"
- **WHEN** the user opens any page
- **THEN** the administration navigation shows "Roles" and none of the resource entries

### Requirement: Resource list
The resource page SHALL list all resources sorted by group name (resources without group last), then by name, with name, group, price per hour, number of instances, default schedule and booking access ("all" or the role names). The list SHALL be filterable by group.

#### Scenario: List resources
- **GIVEN** "Laser cutter" (group "Laser cutting", 5.00, 1, "Lab", role "Laser"), "Prusa MK4" (group "3D printing", 1.00, 4, "Lab", all) and "Coffee machine" (no group)
- **WHEN** an authorized user opens `/resources`
- **THEN** the order is "Prusa MK4", "Laser cutter", "Coffee machine" with these values

#### Scenario: Filter by group
- **WHEN** the user filters by "3D printing"
- **THEN** only resources of "3D printing" are listed

### Requirement: Delete a resource from the UI
Deleting a resource SHALL require confirming a dialog that names the resource, the number of its bookings that will be deleted or lose the resource, and that users of upcoming bookings are notified by email.

#### Scenario: Cancel deletion
- **WHEN** the user clicks delete on "Laser cutter" and cancels the dialog
- **THEN** "Laser cutter" still exists

#### Scenario: Dialog names bookings
- **GIVEN** "Laser cutter" has 3 bookings
- **WHEN** the user clicks delete on "Laser cutter"
- **THEN** the dialog states that 3 bookings will be deleted

### Requirement: Localized resource pages
All texts of the resource pages SHALL be available in English and German; prices SHALL be shown in the configured currency with the culture's number format.

#### Scenario: German UI
- **GIVEN** the UI language is German
- **AND** the setting `App:Currency` is `EUR`
- **WHEN** an authorized user opens `/resources`
- **THEN** all labels are German
- **AND** 1.5 is shown as "1,50 €"

#### Scenario: Configured currency
- **GIVEN** the setting `App:Currency` is `CHF`
- **AND** the UI language is German
- **WHEN** an authorized user opens `/resources`
- **THEN** 1.5 is shown as "1,50 CHF" and no amount is converted

### Requirement: Resource form
An authorized user SHALL create and edit a resource in one form with all resource data, group, booking access (all or role selection), default schedule, role schedules, end rule, cancellation deadline (empty = users cannot cancel) and assigned options with their "required" flag. Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

#### Scenario: Edit a resource
- **WHEN** the user changes the price of "Laser cutter" to 6.00 and saves
- **THEN** a success message is shown and the list shows 6.00

#### Scenario: Validation error
- **WHEN** the user saves a resource with slot length 25
- **THEN** an error is shown at the slot length and the entered values remain

#### Scenario: Assign an option
- **WHEN** the user assigns "Material" as required to "Prusa MK4" and saves
- **THEN** "Prusa MK4" uses "Material" as required option

#### Scenario: Disable self-cancellation
- **WHEN** the user clears the cancellation deadline of "Laser cutter" and saves
- **THEN** users can no longer cancel their own bookings of "Laser cutter"

### Requirement: Copy a resource
The resource list SHALL offer "copy" for every resource. It SHALL open the new resource form filled with all settings of that resource, including group, options, access roles and role schedules, and the name followed by "(copy)". Nothing SHALL be saved until the user saves the form.

#### Scenario: Second machine of the same kind
- **GIVEN** a resource "Laser cutter" with the option "Material" and the access role "Laser"
- **WHEN** the user chooses "copy", renames it to "Laser cutter 2" and saves
- **THEN** "Laser cutter 2" exists with the option "Material" and the access role "Laser", and "Laser cutter" is unchanged

### Requirement: Sort and search the resource list
The resource list SHALL be sortable by name, group, price, instances, default schedule or booking access, ascending or descending. A search field SHALL filter it by name, group and default schedule, case-insensitive. Without a sorted column the order of "Resource list" applies.

#### Scenario: Sort and search
- **GIVEN** resources "Laser cutter", "Prusa MK4" and "Coffee machine"
- **WHEN** the user sorts by name descending and searches "c"
- **THEN** the order is "Laser cutter", "Coffee machine"

#### Scenario: No match
- **WHEN** the user searches "xyz"
- **THEN** the list says that no entries match the search or filters

### Requirement: Booking fields in resource and group forms
The resource form and the group form SHALL offer a list of booking fields with label, type, choices, checklist items or maximum length, required, link, phase ("when booking", "feedback") and, for feedback fields, who gives them ("user", "staff", "both", "either"). Fields SHALL be added, removed and reordered like event registration questions.

#### Scenario: Add a field to a resource
- **WHEN** the user adds the required text field "Cost centre" asked when booking to "Laser cutter" and saves
- **THEN** booking "Laser cutter" asks for "Cost centre"
