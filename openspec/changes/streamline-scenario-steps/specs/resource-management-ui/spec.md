## MODIFIED Requirements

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
