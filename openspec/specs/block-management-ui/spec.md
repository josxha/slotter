# block-management-ui Specification

## Purpose

Defines the page to list, create, change, end and delete blocks, its permission and navigation entry.

## Requirements

### Requirement: Manage blocks permission
The permission catalog SHALL contain "Manage blocks". Only signed-in users holding it SHALL access `/blocks` and its subpages. It SHALL be independent of "Manage resources".

#### Scenario: Without permission
- **GIVEN** a user who holds "Manage resources" but not "Manage blocks"
- **WHEN** the user opens `/blocks`
- **THEN** the access denied page is shown

### Requirement: Navigation entry
The navigation SHALL show "Blocks" among the entries for daily work, after "Events", to users with "Manage blocks".

#### Scenario: Entry shown
- **GIVEN** a user who holds only "Manage blocks"
- **WHEN** the user opens any page
- **THEN** the navigation shows "Blocks" and no category heading

### Requirement: Block list
`/blocks` SHALL list blocks with resources, start, end ("until further notice" if none), blocked instances, reason and creator, sorted by start descending. Filters: resource, resource group and period "current and upcoming" (default), "past" or "all". Running blocks SHALL be marked. Blocks of events SHALL show "Event" and the event name; for holders of "Manage events" the name SHALL link to the event.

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

### Requirement: Block form
`/blocks/new` and `/blocks/{id}` SHALL offer resources (multi-select, with selecting all resources of a group or all resources), start date and time, end date and time or "until further notice", blocked instances ("all" or a number) and reason. The start SHALL default to now on create. Validation messages SHALL appear at the fields.

#### Scenario: Select a group
- **WHEN** the user selects group "3D printing" in the resource selection
- **THEN** all resources of "3D printing" are selected and can be deselected one by one

### Requirement: Conflict dialog
If saving finds conflicting bookings, the page SHALL show them with user, resources, interval and a choice "keep" or "cancel" per booking, preset to "keep", plus "cancel all". Confirming SHALL save; aborting SHALL save nothing.

#### Scenario: Abort
- **GIVEN** the dialog lists one booking
- **WHEN** the user aborts
- **THEN** neither the block nor the booking changes

### Requirement: End now and delete from the UI
The list and the form SHALL offer "end now" for running blocks and "delete" with confirmation for every block. Blocks of events SHALL offer neither and SHALL NOT open in the form.

#### Scenario: Delete
- **WHEN** the user deletes a block and confirms
- **THEN** it is no longer listed

#### Scenario: Block of an event
- **GIVEN** the event "Laser cutter introduction" is running
- **WHEN** an authorized user opens `/blocks`
- **THEN** its row offers neither "end now" nor "delete"

### Requirement: Localized block pages
All texts of the block pages SHALL be available in English and German. Dates and times SHALL be local wall-clock times of the installation.

#### Scenario: German page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/blocks`
- **THEN** all labels are German

### Requirement: Copy a block
The block list SHALL offer "copy" for every block that belongs to no event. It SHALL open the new block form filled with the resources, period, instances and reason of that block. Nothing SHALL be saved until the user saves the form; saving SHALL check conflicts as for a new block.

#### Scenario: Maintenance next week
- **GIVEN** a block "Maintenance" for "Laser cutter" on Monday 08:00–10:00
- **WHEN** the user chooses "copy", sets the date to the next Monday and saves
- **THEN** a second block exists on the next Monday 08:00–10:00, and the first is unchanged

### Requirement: Sort and search the block list
The block list SHALL be sortable by period (by start), resources, instances, reason or creator. A search field SHALL filter the loaded entries by resources, reason or event name and creator, case-insensitive.

#### Scenario: Search by reason
- **GIVEN** blocks with reasons "Maintenance" and "Inventory"
- **WHEN** the user searches "maint"
- **THEN** only the block "Maintenance" is listed
