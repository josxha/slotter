## MODIFIED Requirements

### Requirement: Block form
`/blocks/new` and `/blocks/{id}` SHALL offer resources (multi-select of single resources and sets, with selecting all resources of a group or all resources), start date and time, end date and time or "until further notice" and reason. Members SHALL NOT be offered in the resource selection; see "Members in the block form". The start SHALL default to now on create. Validation messages SHALL appear at the fields.

#### Scenario: Select a group
- **WHEN** the user selects group "3D printing" in the resource selection
- **THEN** all resources of "3D printing" are selected and can be deselected one by one

### Requirement: Block list
`/blocks` SHALL list blocks with resources, start, end ("until further notice" if none), reason and creator, sorted by start descending. A resource blocked with a number SHALL show it with the instances of the resource, e.g. "Prusa MK4 (1 of 4)". Filters: resource, resource group and period "current and upcoming" (default), "past" or "all". Running blocks SHALL be marked. Blocks of events SHALL show "Event" and the event name; for holders of "Manage events" the name SHALL link to the event.

#### Scenario: Default filter
- **GIVEN** a block that ended yesterday and one that starts tomorrow
- **WHEN** an authorized user opens `/blocks`
- **THEN** only the one that starts tomorrow is listed

#### Scenario: Filter by group
- **GIVEN** blocks for "Prusa MK4" (group "3D printing") and "Laser cutter" (group "Laser")
- **WHEN** the user filters by "3D printing"
- **THEN** only the block for "Prusa MK4" is listed

#### Scenario: Block of an event
- **GIVEN** the event "Laser cutter introduction" occupies "Laser cutter" tomorrow
- **WHEN** a user with "Manage blocks" but not "Manage events" opens `/blocks`
- **THEN** the list shows "Event: Laser cutter introduction" for "Laser cutter" without a link

### Requirement: Sort and search the block list
The block list SHALL be sortable by period (by start), resources, reason or creator. A search field SHALL filter the loaded entries by resources, reason or event name and creator, case-insensitive.

#### Scenario: Search by reason
- **GIVEN** blocks with reasons "Maintenance" and "Inventory"
- **WHEN** the user searches "maint"
- **THEN** only the block "Maintenance" is listed

## ADDED Requirements

### Requirement: Members in the block form
For each selected set with more than one member the block form SHALL offer "all members" (default), "number of members" with a number up to its members, or "selected members" with a choice of its members. Selected members SHALL be blocked instead of the set. A single resource or a set with one member SHALL show no choice of instances.

#### Scenario: Block a member
- **GIVEN** the set "Prusa MK4" with the members "Prusa MK4 Left" and "Prusa MK4 Right"
- **WHEN** the user opens `/blocks/new`, selects "Prusa MK4" with the selected member "Prusa MK4 Right", enters the reason "Broken nozzle" and saves
- **THEN** a block of "Prusa MK4 Right" exists and "Prusa MK4" is not part of it

#### Scenario: Number of members
- **GIVEN** the set "Prusa MK4" with 3 members
- **WHEN** the user opens `/blocks/new`, selects "Prusa MK4" with 2 members, enters the reason "Service" and saves
- **THEN** a block of 2 instances of "Prusa MK4" exists

#### Scenario: No instance choice for a single resource
- **GIVEN** "Laser cutter" with 1 instance
- **WHEN** the user opens `/blocks/new` and selects "Laser cutter"
- **THEN** no choice of instances is shown
