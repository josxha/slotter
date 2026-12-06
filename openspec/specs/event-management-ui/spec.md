# event-management-ui Specification

## Purpose

Defines the pages to list, create, copy, change, cancel and delete events, their permission and navigation entry.

## Requirements

### Requirement: Manage events permission
The permission catalog SHALL contain "Manage events". Only signed-in users holding it SHALL access `/events` and its subpages. It SHALL be independent of "Manage blocked times" and "manage resources".

#### Scenario: Without permission
- **GIVEN** a signed-in user with "Manage blocked times" but not "Manage events"
- **WHEN** the user opens `/events`
- **THEN** the access denied page is shown

### Requirement: Events navigation entry
The main navigation SHALL show "Events" as a top-level entry after "My bookings" to users with "Manage events". The administration navigation SHALL NOT list it.

#### Scenario: Entry shown
- **GIVEN** a user whose only permission is "Manage events"
- **WHEN** the user opens any page
- **THEN** the main navigation shows "Events" and no administration group is shown

### Requirement: Event list
`/events` SHALL list events with name, start, end, used and blocked resources with instances if not all, places, fee, responsible user and status. Filters: period "current and upcoming" (default, sorted by start ascending), "past" or "all" (sorted by start descending), and "show cancelled" (default off). Running events SHALL be marked.

#### Scenario: Default filter
- **GIVEN** an event that ended yesterday, a cancelled event tomorrow and a scheduled event tomorrow
- **WHEN** an authorized user opens `/events`
- **THEN** only the scheduled event tomorrow is listed

#### Scenario: Show cancelled
- **GIVEN** the same events
- **WHEN** the user turns on "show cancelled"
- **THEN** both events tomorrow are listed and the cancelled one shows its reason

### Requirement: Event form
`/events/new` and `/events/{id}` SHALL offer name, description, start date and time, end date and time (to the minute), places, fee per participant, responsible user (search by name, user name or email) and two resource selections "Uses" and "Blocks" (multi-select, with selecting all resources of a group, each resource in at most one of them) with instances per resource ("all" or a number). Validation messages SHALL appear at the fields.

#### Scenario: Odd end time
- **WHEN** the user enters start 09:45 and end 11:15
- **THEN** the form accepts both times without rounding

#### Scenario: Instances per resource
- **WHEN** the user adds "Laser cutter" to "Uses" and "Prusa MK4" with 4 instances to "Blocks" with 2 instances
- **THEN** the event is saved using "Laser cutter" and blocking 2 of 4 instances of "Prusa MK4"

### Requirement: Copy an event
The list and the form SHALL offer "copy" for every event. It SHALL open `/events/new` filled with the name, description, times, places, responsible user and resources of that event, without status. Nothing SHALL be saved until the user saves the form.

#### Scenario: Next introduction date
- **GIVEN** an event "Laser cutter introduction" Monday 09:45–11:15
- **WHEN** the user chooses "copy", sets the date to Thursday and saves
- **THEN** a second event exists Thursday 09:45–11:15 and the first is unchanged

### Requirement: Event conflict dialog
If saving finds conflicting bookings, the page SHALL show the same dialog as for blocked times: user, resources, interval and "keep" or "cancel" per booking, preset to "keep", plus "cancel all". Confirming SHALL save; aborting SHALL save nothing.

#### Scenario: Abort
- **GIVEN** the dialog lists one booking
- **WHEN** the user aborts
- **THEN** neither the event nor the booking changes

### Requirement: Cancel and delete from the UI
The list and the form SHALL offer "cancel" for scheduled events that have not ended, with a dialog that requires a reason, and "delete" with confirmation for cancelled or ended events. Ended and cancelled events SHALL open read-only.

#### Scenario: Cancel from the list
- **WHEN** the user chooses "cancel" for an event, enters "Trainer ill" and confirms
- **THEN** the event is listed as cancelled only with "show cancelled" on

### Requirement: Localized event pages
All texts of the event pages and emails SHALL be available in English and German. Dates and times SHALL be local wall-clock times of the installation.

#### Scenario: German page
- **WHEN** a user with German UI opens `/events`
- **THEN** all labels are German

### Requirement: History on the event page
`/events/{id}` SHALL list the event's history entries newest first, each with time, acting user and a summary ("interval and resources changed"). Selecting a change entry SHALL show each changed field as lines like the booking history: unchanged lines plain, removed lines red with "−", added lines green with "+". Resources SHALL use one line per resource with mode and, if not all, the number of instances.

#### Scenario: Show a resource change
- **GIVEN** a history entry where the event blocked 2 instances of "Prusa MK4" before and all instances after
- **WHEN** the user selects the entry
- **THEN** "− Blocks: Prusa MK4 (2 instances)" is shown in red and "+ Blocks: Prusa MK4" in green

### Requirement: Cancellation in the history
Selecting a cancelled entry SHALL show the cancellation reason. The history SHALL also be shown for cancelled and ended events.

#### Scenario: Cancelled event
- **GIVEN** the event was cancelled with reason "Trainer ill"
- **WHEN** the user opens the event and selects the entry "cancelled"
- **THEN** "Trainer ill" is shown
