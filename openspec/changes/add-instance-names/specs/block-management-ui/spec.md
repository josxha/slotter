## MODIFIED Requirements

### Requirement: Block list
`/blocks` SHALL list blocks with resources, start, end ("until further notice" if none), blocked instances ("all", the number, or the selected instance names per resource), reason and creator, sorted by start descending. Filters: resource, resource group and period "current and upcoming" (default), "past" or "all". Running blocks SHALL be marked. Blocks of events SHALL show "Event" and the event name; for holders of "Manage events" the name SHALL link to the event.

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

#### Scenario: Selected instances in the list
- **GIVEN** a block of the instances "1" and "3" of "Prusa MK4" tomorrow
- **WHEN** an authorized user opens `/blocks`
- **THEN** the block shows the instances "Prusa MK4: 1, 3"

### Requirement: Block form
`/blocks/new` and `/blocks/{id}` SHALL offer resources (multi-select, with selecting all resources of a group or all resources), start date and time, end date and time or "until further notice", blocked instances ("all", a number, or "selected"; "selected" lists the instance names of each selected resource with several instances to choose from) and reason. The start SHALL default to now on create. Validation messages SHALL appear at the fields.

#### Scenario: Select a group
- **WHEN** the user selects group "3D printing" in the resource selection
- **THEN** all resources of "3D printing" are selected and can be deselected one by one

#### Scenario: Select an instance
- **GIVEN** "Prusa MK4" with the instances "1", "2" and "3"
- **WHEN** the user opens `/blocks/new`, selects "Prusa MK4", chooses "selected" and selects instance "2"
- **THEN** after saving, the block blocks instance "2" of "Prusa MK4"

### Requirement: Copy a block
The block list SHALL offer "copy" for every block that belongs to no event. It SHALL open the new block form filled with the resources, period, instances (including selected instances) and reason of that block. Nothing SHALL be saved until the user saves the form; saving SHALL check conflicts as for a new block.

#### Scenario: Maintenance next week
- **GIVEN** a block "Maintenance" for "Laser cutter" on Monday 08:00–10:00
- **WHEN** the user chooses "copy", sets the date to the next Monday and saves
- **THEN** a second block exists on the next Monday 08:00–10:00, and the first is unchanged

### Requirement: Sort and search the block list
The block list SHALL be sortable by period (by start), resources, instances, reason or creator. A search field SHALL filter the loaded entries by resources, selected instance names, reason or event name and creator, case-insensitive.

#### Scenario: Search by reason
- **GIVEN** blocks with reasons "Maintenance" and "Inventory"
- **WHEN** the user searches "maint"
- **THEN** only the block "Maintenance" is listed
