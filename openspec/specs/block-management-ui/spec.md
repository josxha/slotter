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

### Requirement: Block form
`/blocks/new` and `/blocks/{id}` SHALL offer resources (multi-select of single resources and sets, with selecting all resources of a group or all resources), start date and time, end date and time or "until further notice" and reason. Members SHALL NOT be offered in the resource selection; see "Members in the block form". The start SHALL default to now on create. Validation messages SHALL appear at the fields.

#### Scenario: Select a group
- **WHEN** the user selects group "3D printing" in the resource selection
- **THEN** all resources of "3D printing" are selected and can be deselected one by one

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
The block list SHALL be sortable by period (by start), resources, reason or creator. A search field SHALL filter the loaded entries by resources, reason or event name and creator, case-insensitive.

#### Scenario: Search by reason
- **GIVEN** blocks with reasons "Maintenance" and "Inventory"
- **WHEN** the user searches "maint"
- **THEN** only the block "Maintenance" is listed

### Requirement: Conflicting bookings on the block page
`/blocks/{id}` SHALL list the bookings that conflict with the block (see blocks) with user, resources and interval, by start. Each SHALL offer "Cancel booking", which cancels it after confirmation. A cancelled or no longer conflicting booking SHALL disappear from the list. Without conflicting bookings the list SHALL NOT be shown.

#### Scenario: Conflicts listed
- **GIVEN** the booking of "jdoe" Wednesday 13:00–14:00 conflicts with a block for "Laser cutter"
- **WHEN** an authorized user opens the page of that block
- **THEN** the page lists the booking of "jdoe" for "Laser cutter" Wednesday 13:00–14:00

#### Scenario: Cancel from the list
- **GIVEN** the page of a block lists the booking of "jdoe"
- **WHEN** the user chooses "Cancel booking" and confirms
- **THEN** the booking of "jdoe" is cancelled and no longer listed

#### Scenario: No conflicts
- **GIVEN** no booking conflicts with a block
- **WHEN** an authorized user opens the page of that block
- **THEN** no list of conflicting bookings is shown

### Requirement: Page after saving a block
After a block is saved, the page of the block SHALL be shown with "Block saved. 2 bookings conflict with it." (number of conflicting bookings, singular for one) if bookings conflict with it; otherwise the block list SHALL be shown with "Block saved.".

#### Scenario: Save over a booking
- **GIVEN** "jdoe" has booked "Laser cutter" Wednesday 13:00–14:00
- **WHEN** an authorized user saves a block for "Laser cutter" Monday–Friday
- **THEN** the page of the block is shown with "Block saved. 1 booking conflicts with it." and lists the booking of "jdoe"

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
