# event-management-ui Specification

## Purpose

Defines the pages to list, create, copy, change, cancel and delete events, their permission and navigation entry.

## Requirements

### Requirement: Manage events permission
The permission catalog SHALL contain "Manage events". Only signed-in users holding it SHALL access `/events/new`, `/events/{id}/edit` and the management functions of `/events` and `/events/{id}`. `/events` and `/events/{id}` SHALL be open to all signed-in users (see event-registration-ui). It SHALL be independent of "Manage blocks" and "Manage resources".

#### Scenario: Without permission
- **GIVEN** a user who holds "Manage blocks" but not "Manage events"
- **WHEN** the user opens `/events/new`
- **THEN** the access denied page is shown

#### Scenario: Participant opens the overview
- **GIVEN** a user who holds no permission
- **WHEN** the user opens `/events`
- **THEN** the events overview is shown without management functions

### Requirement: Events navigation entry
The main navigation SHALL show "Events" as a top-level entry after "Bookings" to all signed-in users. The administration navigation SHALL NOT list it.

#### Scenario: Entry shown
- **GIVEN** a user who holds only "Manage events"
- **WHEN** the user opens any page
- **THEN** the main navigation shows "Events" and no administration group is shown

#### Scenario: Entry for participants
- **GIVEN** a user who holds no permission
- **WHEN** the user opens any page
- **THEN** the main navigation shows "Events"

### Requirement: Event list
For users with "Manage events" `/events` SHALL offer a second view "Manage" listing events with name, start, end, used and blocked resources with instances if not all, places, registered participants, users on the waiting list, fee, responsible user and status, sorted by start ascending. Filters: period from and to (default from today, open end; an event is listed when its period overlaps the range) and "show cancelled" (default off). Running events SHALL be marked.

#### Scenario: Default filter
- **GIVEN** an event that ended yesterday, a cancelled event tomorrow and a scheduled event tomorrow
- **WHEN** an authorized user opens the view "Manage"
- **THEN** only the scheduled event tomorrow is listed

#### Scenario: Default period shown
- **WHEN** an authorized user opens the view "Manage"
- **THEN** the filter "from" shows today and the filter "to" is empty

#### Scenario: Events of a period
- **GIVEN** an event next week and an event in three weeks
- **WHEN** an authorized user opens the view "Manage"
- **AND** the user sets the filter "to" to the end of next week
- **THEN** only the event next week is listed

#### Scenario: Past events
- **GIVEN** an event that ended yesterday, a cancelled event tomorrow and a scheduled event tomorrow
- **WHEN** an authorized user opens the view "Manage"
- **AND** the user clears the filter "from"
- **THEN** the event that ended yesterday and the scheduled event tomorrow are listed

#### Scenario: Running event stays listed
- **GIVEN** an event that started yesterday and ends tomorrow
- **WHEN** an authorized user opens the view "Manage"
- **THEN** the event is listed and marked as running

#### Scenario: Show cancelled
- **GIVEN** the same events
- **WHEN** the user turns on "show cancelled"
- **THEN** both events tomorrow are listed and the cancelled one shows its reason

#### Scenario: Waiting users in the list
- **GIVEN** a full event tomorrow with 2 users on the waiting list
- **WHEN** an authorized user opens the view "Manage"
- **THEN** the event shows 2 users on the waiting list

### Requirement: Event form
`/events/new` and `/events/{id}/edit` SHALL offer name, description, start and end date and time (to the minute), places, fee per participant, responsible user (search by name, user name or email), resource selections "Uses" and "Blocks" (multi-select, all resources of a group selectable, a resource in one or both) with instances per resource and selection ("all" or a number), and the registration settings (see event-registration-ui). Validation messages SHALL appear at the fields.

#### Scenario: Odd end time
- **WHEN** the user enters start 09:45 and end 11:15
- **THEN** the form accepts both times without rounding

#### Scenario: Instances per resource
- **WHEN** the user adds "Laser cutter" to "Uses" and "Prusa MK4" with 4 instances to "Blocks" with 2 instances
- **THEN** the event is saved using "Laser cutter" and blocking 2 of 4 instances of "Prusa MK4"

#### Scenario: Resource in both selections
- **WHEN** the user adds "Prusa MK4" with 4 instances to "Uses" with 1 instance and to "Blocks" with 1 instance
- **THEN** the event is saved using 1 of 4 and blocking 1 of 4 instances of "Prusa MK4"

### Requirement: Copy an event
The list and the event page SHALL offer "copy" for every event. It SHALL open `/events/new` filled with the name, description, times, places, fee, responsible user, resources and registration settings with questions of that event, without status and registrations. Nothing SHALL be saved until the user saves the form.

#### Scenario: Next introduction date
- **GIVEN** an event "Laser cutter introduction" Monday 09:45–11:15 with registration and the question "I passed the online quiz"
- **WHEN** the user chooses "copy", sets the date to Thursday and saves
- **THEN** a second event exists Thursday 09:45–11:15 with the same question and no registrations, and the first is unchanged

### Requirement: Event conflict dialog
If saving finds conflicting bookings, the page SHALL show them with user, resources, interval and a choice "keep" or "cancel" per booking, preset to "keep", plus "cancel all". Confirming SHALL save; aborting SHALL save nothing.

#### Scenario: Abort
- **GIVEN** the dialog lists one booking
- **WHEN** the user aborts
- **THEN** neither the event nor the booking changes

### Requirement: Cancel and delete from the UI
The list and the event page SHALL offer "cancel" for scheduled events that have not ended, with a dialog that requires a reason and states the number of registered participants who will be notified, and "delete" with confirmation for cancelled or ended events. Ended and cancelled events SHALL NOT open in the form.

#### Scenario: Cancel from the list
- **WHEN** the user chooses "cancel" for an event, enters "Trainer ill" and confirms
- **THEN** the event is listed as cancelled only with "show cancelled" on

### Requirement: Localized event pages
All texts of the event pages and emails SHALL be available in English and German. Dates and times SHALL be local wall-clock times of the installation.

#### Scenario: German page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/events`
- **THEN** all labels are German

### Requirement: History on the event page
`/events/{id}` SHALL list the event's history entries newest first, each with time, acting user and a summary ("interval and resources changed"). Selecting a change entry SHALL show each changed field as lines like the booking history: unchanged lines plain, removed lines marked with "−", added lines marked with "+". Resources SHALL use one line per resource with mode and, if not all, the number of instances.

#### Scenario: Show a resource change
- **GIVEN** a history entry where the event blocked 2 instances of "Prusa MK4" before and all instances after
- **WHEN** the user selects the entry
- **THEN** "− Blocks: Prusa MK4 (2 instances)" is shown as removed and "+ Blocks: Prusa MK4" as added

### Requirement: Cancellation in the history
Selecting a cancelled entry SHALL show the cancellation reason. An automatic cancellation SHALL show "automatic" instead of the acting user. The history SHALL also be shown for cancelled and ended events.

#### Scenario: Cancelled event
- **GIVEN** the event was cancelled with reason "Trainer ill"
- **WHEN** the user opens the event and selects the entry "cancelled"
- **THEN** "Trainer ill" is shown

#### Scenario: Cancelled automatically
- **GIVEN** the event was cancelled automatically because the minimum was not reached
- **WHEN** the user opens the event
- **THEN** the entry "cancelled" shows "automatic" as acting user

### Requirement: Sort and search the event list
The view "Manage" SHALL be sortable by name, period (by start), resources, registered participants, fee or responsible user. A search field SHALL filter the loaded events by name, resources and responsible user, case-insensitive.

#### Scenario: Sort by name
- **GIVEN** upcoming events "Resin workshop" and "Laser introduction"
- **WHEN** the user sorts the view "Manage" by name
- **THEN** "Laser introduction" is listed first

### Requirement: Keep the duration
In the form for a new event, also when copying, changing the start date or start time SHALL move the end by the same amount. Changing the end date or end time to a point before the start SHALL move the start so that the previous duration is kept. Changing the end to a point after the start SHALL keep the start.

#### Scenario: Move the start
- **GIVEN** the event form shows start Monday 09:00 and end Monday 11:00
- **WHEN** the user changes the start date to Wednesday
- **THEN** the end is Wednesday 11:00

#### Scenario: Move the start time
- **GIVEN** the event form shows start Monday 09:00 and end Monday 11:00
- **WHEN** the user changes the start time to 10:30
- **THEN** the end is Monday 12:30

#### Scenario: End before the start
- **GIVEN** the event form shows start Monday 09:00 and end Monday 11:00
- **WHEN** the user changes the end time to 08:00
- **THEN** the start is Monday 06:00

#### Scenario: Longer event
- **GIVEN** the event form shows start Monday 09:00 and end Monday 11:00
- **WHEN** the user changes the end time to 12:00
- **THEN** the start is Monday 09:00

### Requirement: Fixed date when editing
`/events/{id}/edit` SHALL show start and end date and time without allowing them to be changed.

#### Scenario: Edit form
- **GIVEN** an event tomorrow 09:45–11:15
- **WHEN** an authorized user opens the event's edit page
- **THEN** start and end cannot be changed

### Requirement: Budget in the event form
The event form SHALL offer "Budget": "none" or one of the budgets the responsible user may charge for the event's period, with its remaining amount. The event page SHALL show the budget to holders of "Manage events".

#### Scenario: Event on a budget
- **GIVEN** "assistant" is a member of "Drone prototype"
- **WHEN** the user chooses responsible "assistant" and budget "Drone prototype" in the event form and saves
- **THEN** the event page shows the budget "Drone prototype"
