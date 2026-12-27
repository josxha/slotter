## MODIFIED Requirements

### Requirement: Permission for resource pages
The permission catalog SHALL contain "Manage resources". Only signed-in users holding it SHALL access the resource pages (`/resources`), group pages (`/resource-groups`), option pages (`/resource-options`) and booking field pages (`/booking-fields`), each with `/new` and `/{id}`. Anonymous visitors SHALL be redirected to sign-in.

#### Scenario: Unauthorized user
- **GIVEN** a user who holds every permission but not "Manage resources"
- **WHEN** the user opens `/resources`, `/resource-groups`, `/resource-options` or `/booking-fields`
- **THEN** the access denied page is shown

#### Scenario: Anonymous visitor
- **WHEN** a visitor who is not signed in opens `/resources`
- **THEN** the sign-in page is shown

### Requirement: Navigation entry
The administration navigation SHALL show "Resources", "Resource groups", "Options" and "Booking fields" to users with "Manage resources".

#### Scenario: Without permission
- **GIVEN** a user who holds only "Manage roles"
- **WHEN** the user opens any page
- **THEN** the administration navigation shows "Roles" and none of the resource entries

### Requirement: Booking fields in resource and group forms
The resource form and the group form SHALL offer a list of assigned booking fields, each chosen from the field list with a flag "required" (not offered for checklists), showing its type and phase. Fields SHALL be added, removed and reordered like event registration questions.

#### Scenario: Add a field to a resource
- **GIVEN** the text field "Cost centre" asked when booking exists
- **WHEN** the user assigns the field "Cost centre" as required to "Laser cutter" and saves
- **THEN** booking "Laser cutter" asks for "Cost centre"

## ADDED Requirements

### Requirement: New booking field from the resource and group forms
The resource form and the group form SHALL offer "New booking field", which adds a field with all field data directly in the form. The field SHALL be created in the field list and assigned only in the same save as the resource or group; the rules of booking-fields, "Field definitions", SHALL apply.

#### Scenario: Create a field while editing a group
- **WHEN** the user adds the new select field "Paid by" with the choices "Internal team" and "Invoice" to group "Wood shop" and saves
- **THEN** the field "Paid by" exists in the field list
- **AND** "Wood shop" has "Paid by" assigned

#### Scenario: Leave the group form without saving
- **WHEN** the user adds the new field "Paid by" to group "Wood shop"
- **AND** the user leaves the group form without saving
- **THEN** no field "Paid by" exists
