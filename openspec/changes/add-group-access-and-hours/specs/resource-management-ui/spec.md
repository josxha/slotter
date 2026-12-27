## MODIFIED Requirements

### Requirement: Resource list
The resource page SHALL list all resources sorted by group name (resources without group last), then by name, with name, group, price with unit, number of instances, default schedule and booking access ("all" or the role names). Default schedule and access SHALL be the values that apply, marked when they come from the group. The list SHALL be filterable by group.

#### Scenario: List resources
- **GIVEN** "Laser cutter" (group "Laser cutting", 5.00, 1, "Lab", role "Laser"), "Prusa MK4" (group "3D printing", 1.00, 4, "Lab", all) and "Coffee machine" (no group)
- **WHEN** an authorized user opens `/resources`
- **THEN** the order is "Prusa MK4", "Laser cutter", "Coffee machine" with these values

#### Scenario: Filter by group
- **WHEN** the user filters by "3D printing"
- **THEN** only resources of "3D printing" are listed

#### Scenario: Values from the group
- **GIVEN** group "3D printing" with default schedule "Lab" and access restricted to role "Printing"; "Prusa MK4" in that group uses both from the group
- **WHEN** an authorized user opens `/resources`
- **THEN** "Prusa MK4" shows "Lab" and "Printing", each marked as from the group

## ADDED Requirements

### Requirement: Group settings in the resource form
When the selected group has booking access set, the resource form SHALL offer for access "from group", "group plus own roles" and "own"; when it has opening hours, "from group" and "own" for the opening hours. "From group" SHALL be preselected for new resources. Settings used from the group SHALL show the group's values without letting them be edited.

#### Scenario: New resource in a group
- **GIVEN** group "3D printing" with default schedule "Lab" and access restricted to role "Printing"
- **WHEN** the user opens `/resources/new` and selects the group "3D printing"
- **THEN** access and opening hours are set to "from group" and show "Printing" and "Lab"

#### Scenario: Override the group's opening hours
- **GIVEN** "Prusa MK4" uses the opening hours from group "3D printing"
- **WHEN** the user sets its opening hours to "own", selects the default schedule "Workshop" and saves
- **THEN** "Prusa MK4" uses "Workshop" as default schedule

### Requirement: Booking access and opening hours in the group form
The group form SHALL offer booking access ("not set", "all" or a role selection) and opening hours ("none", or a default schedule with role schedules). Validation errors, including settings still used by resources, SHALL be shown in the form and nothing SHALL be saved while errors exist.

#### Scenario: Set opening hours for a group
- **WHEN** the user opens "3D printing", sets the default schedule "Lab" and saves
- **THEN** "3D printing" has the opening hours "Lab"
