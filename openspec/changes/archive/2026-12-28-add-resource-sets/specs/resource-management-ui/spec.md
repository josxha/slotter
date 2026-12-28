## MODIFIED Requirements

### Requirement: Resource list
The resource page SHALL list all resources sorted by group name, then by name, with name, group, price with unit, number of instances, default schedule and booking access ("all" or the role names). Members SHALL NOT be rows of their own: a set SHALL be collapsed and SHALL expand to list its members below it, with links to their forms, also when the list is sorted. The list SHALL be filterable by group.

#### Scenario: List resources
- **GIVEN** "Laser cutter" (group "Laser cutting", 5.00, 1, "Lab", role "Laser"), the set "Prusa MK4" (group "3D printing", 1.00, 4 members, "Lab", all) and "Coffee machine" (group "Other")
- **WHEN** an authorized user opens `/resources`
- **THEN** the order is "Prusa MK4", "Laser cutter", "Coffee machine" with these values

#### Scenario: Expand a set
- **GIVEN** the set "Prusa MK4" with 2 members
- **WHEN** the user expands "Prusa MK4" in the list
- **THEN** "Prusa MK4 1" and "Prusa MK4 2" are listed below "Prusa MK4"

#### Scenario: Filter by group
- **WHEN** the user filters by "3D printing"
- **THEN** only resources of "3D printing" are listed

### Requirement: Resource form
An authorized user SHALL create and edit a resource in one form with name, description, kind, group (required), the overrides (see "Overrides in the resource form") and assigned options with their "required" flag. See "Members in the resource form" for kinds and members. Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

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

## ADDED Requirements

### Requirement: Members in the resource form
The kind SHALL be "single resource" or "set"; an existing resource SHALL also offer "member of a set", so it can join or leave a set. For a member the form SHALL show only name, description and its set. For a saved set the form SHALL list its members with links and SHALL add a new member from a name and a description; new members SHALL be created only there. Before a set is saved it SHALL offer no members.

#### Scenario: Add a member to a set
- **GIVEN** the set "Prusa MK4" with 2 members
- **WHEN** the user opens the form of "Prusa MK4" and adds the member "Prusa MK4 Back"
- **THEN** "Prusa MK4" lists 3 members and has 3 instances

#### Scenario: No member kind for a new resource
- **WHEN** the user opens the form for a new resource
- **THEN** the kind offers only "single resource" and "set"

#### Scenario: Member form
- **GIVEN** the member "Prusa MK4 Left" of the set "Prusa MK4"
- **WHEN** the user opens the form of "Prusa MK4 Left"
- **THEN** only name, description and the set "Prusa MK4" are shown
