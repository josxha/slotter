# blocked-time-management-ui Specification

## Purpose

Defines the page to list, create, change, end and delete blocked times, its permission and navigation entry.

## Requirements

### Requirement: Manage blocked times permission
The permission catalog SHALL contain "Manage blocked times". Only signed-in users holding it SHALL access `/blocked-times` and its subpages. It SHALL be independent of "Manage resources".

#### Scenario: Without permission
- **GIVEN** a user who holds "Manage resources" but not "Manage blocked times"
- **WHEN** the user opens `/blocked-times`
- **THEN** the access denied page is shown

### Requirement: Navigation entry
The navigation SHALL show "Blocked times" among the entries for daily work, after "Events", to users with "Manage blocked times".

#### Scenario: Entry shown
- **GIVEN** a user who holds only "Manage blocked times"
- **WHEN** the user opens any page
- **THEN** the navigation shows "Blocked times" and no category heading

### Requirement: Blocked time list
`/blocked-times` SHALL list blocked times with resources, start, end ("until further notice" if none), blocked instances, reason and creator, sorted by start descending. Filters: resource, resource group and period "current and upcoming" (default), "past" or "all". Running blocked times SHALL be marked. Blocked times of events SHALL show "Event" and the event name; for holders of "Manage events" the name SHALL link to the event.

#### Scenario: Default filter
- **GIVEN** a blocked time that ended yesterday and one that starts tomorrow
- **WHEN** an authorized user opens `/blocked-times`
- **THEN** only the one that starts tomorrow is listed

#### Scenario: Filter by group
- **GIVEN** blocked times for "Prusa MK4" (group "3D printing") and "Laser cutter" (group "Laser")
- **WHEN** the user filters by "3D printing"
- **THEN** only the blocked time for "Prusa MK4" is listed

#### Scenario: Blocked time of an event
- **GIVEN** the event "Laser cutter introduction" occupies "Laser cutter" tomorrow
- **WHEN** a user with "Manage blocked times" but not "Manage events" opens `/blocked-times`
- **THEN** the list shows "Event: Laser cutter introduction" for "Laser cutter" without a link

### Requirement: Blocked time form
`/blocked-times/new` and `/blocked-times/{id}` SHALL offer resources (multi-select, with selecting all resources of a group or all resources), start date and time, end date and time or "until further notice", blocked instances ("all" or a number) and reason. The start SHALL default to now on create. Validation messages SHALL appear at the fields.

#### Scenario: Select a group
- **WHEN** the user selects group "3D printing" in the resource selection
- **THEN** all resources of "3D printing" are selected and can be deselected one by one

### Requirement: Conflict dialog
If saving finds conflicting bookings, the page SHALL show them with user, resources, interval and a choice "keep" or "cancel" per booking, preset to "keep", plus "cancel all". Confirming SHALL save; aborting SHALL save nothing.

#### Scenario: Abort
- **GIVEN** the dialog lists one booking
- **WHEN** the user aborts
- **THEN** neither the blocked time nor the booking changes

### Requirement: End now and delete from the UI
The list and the form SHALL offer "end now" for running blocked times and "delete" with confirmation for every blocked time. Blocked times of events SHALL offer neither and SHALL NOT open in the form.

#### Scenario: Delete
- **WHEN** the user deletes a blocked time and confirms
- **THEN** it is no longer listed

#### Scenario: Blocked time of an event
- **GIVEN** the event "Laser cutter introduction" is running
- **WHEN** an authorized user opens `/blocked-times`
- **THEN** its row offers neither "end now" nor "delete"

### Requirement: Localized blocked time pages
All texts of the blocked time pages SHALL be available in English and German. Dates and times SHALL be local wall-clock times of the installation.

#### Scenario: German page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/blocked-times`
- **THEN** all labels are German

### Requirement: Copy a blocked time
The blocked time list SHALL offer "copy" for every blocked time that belongs to no event. It SHALL open the new blocked time form filled with the resources, period, instances and reason of that blocked time. Nothing SHALL be saved until the user saves the form; saving SHALL check conflicts as for a new blocked time.

#### Scenario: Maintenance next week
- **GIVEN** a blocked time "Maintenance" for "Laser cutter" on Monday 08:00–10:00
- **WHEN** the user chooses "copy", sets the date to the next Monday and saves
- **THEN** a second blocked time exists on the next Monday 08:00–10:00, and the first is unchanged

### Requirement: Sort and search the blocked time list
The blocked time list SHALL be sortable by period (by start), resources, instances, reason or creator. A search field SHALL filter the loaded entries by resources, reason or event name and creator, case-insensitive.

#### Scenario: Search by reason
- **GIVEN** blocked times with reasons "Maintenance" and "Inventory"
- **WHEN** the user searches "maint"
- **THEN** only the blocked time "Maintenance" is listed
