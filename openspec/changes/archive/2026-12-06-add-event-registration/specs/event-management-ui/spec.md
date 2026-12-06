## MODIFIED Requirements

### Requirement: Manage events permission
The permission catalog SHALL contain "Manage events". Only signed-in users holding it SHALL access `/events/new`, `/events/{id}/edit` and the management functions of `/events` and `/events/{id}`. `/events` and `/events/{id}` SHALL be open to all signed-in users (see event-registration-ui). It SHALL be independent of "Manage blocked times" and "manage resources".

#### Scenario: Without permission
- **GIVEN** a signed-in user with "Manage blocked times" but not "Manage events"
- **WHEN** the user opens `/events/new`
- **THEN** the access denied page is shown

#### Scenario: Participant opens the overview
- **GIVEN** a signed-in user without permissions
- **WHEN** the user opens `/events`
- **THEN** the events overview is shown without management functions

### Requirement: Events navigation entry
The main navigation SHALL show "Events" as a top-level entry after "My bookings" to all signed-in users. The administration navigation SHALL NOT list it.

#### Scenario: Entry shown
- **GIVEN** a user whose only permission is "Manage events"
- **WHEN** the user opens any page
- **THEN** the main navigation shows "Events" and no administration group is shown

#### Scenario: Entry for participants
- **GIVEN** a signed-in user without permissions
- **WHEN** the user opens any page
- **THEN** the main navigation shows "Events"

### Requirement: Event list
For users with "Manage events" `/events` SHALL offer a second tab "Manage" listing events with name, start, end, used and blocked resources with instances if not all, places, registered participants, fee, responsible user and status. Filters: period "current and upcoming" (default, sorted by start ascending), "past" or "all" (sorted by start descending), and "show cancelled" (default off). Running events SHALL be marked.

#### Scenario: Default filter
- **GIVEN** an event that ended yesterday, a cancelled event tomorrow and a scheduled event tomorrow
- **WHEN** an authorized user opens the tab "Manage"
- **THEN** only the scheduled event tomorrow is listed

#### Scenario: Show cancelled
- **GIVEN** the same events
- **WHEN** the user turns on "show cancelled"
- **THEN** both events tomorrow are listed and the cancelled one shows its reason

### Requirement: Event form
`/events/new` and `/events/{id}/edit` SHALL offer name, description, start and end date and time (to the minute), places, fee per participant, responsible user (search by name, user name or email), resource selections "Uses" and "Blocks" (multi-select, all resources of a group selectable, each resource in one of them) with instances per resource ("all" or a number), and the registration settings (see event-registration-ui). Validation messages SHALL appear at the fields.

#### Scenario: Odd end time
- **WHEN** the user enters start 09:45 and end 11:15
- **THEN** the form accepts both times without rounding

#### Scenario: Instances per resource
- **WHEN** the user adds "Laser cutter" to "Uses" and "Prusa MK4" with 4 instances to "Blocks" with 2 instances
- **THEN** the event is saved using "Laser cutter" and blocking 2 of 4 instances of "Prusa MK4"

### Requirement: Copy an event
The list and the event page SHALL offer "copy" for every event. It SHALL open `/events/new` filled with the name, description, times, places, fee, responsible user, resources and registration settings with questions of that event, without status and registrations. Nothing SHALL be saved until the user saves the form.

#### Scenario: Next introduction date
- **GIVEN** an event "Laser cutter introduction" Monday 09:45–11:15 with registration and the question "I passed the online quiz"
- **WHEN** the user chooses "copy", sets the date to Thursday and saves
- **THEN** a second event exists Thursday 09:45–11:15 with the same question and no registrations, and the first is unchanged

### Requirement: Cancel and delete from the UI
The list and the event page SHALL offer "cancel" for scheduled events that have not ended, with a dialog that requires a reason and states the number of registered participants who will be notified, and "delete" with confirmation for cancelled or ended events. Ended and cancelled events SHALL NOT open in the form.

#### Scenario: Cancel from the list
- **WHEN** the user chooses "cancel" for an event, enters "Trainer ill" and confirms
- **THEN** the event is listed as cancelled only with "show cancelled" on
