## MODIFIED Requirements

### Requirement: Event list
For users with "Manage events" `/events` SHALL offer a second view "Manage" listing events with name, start, end, used and blocked resources with instances if not all, places, registered participants, fee, responsible user and status. Filters: period "current and upcoming" (default, sorted by start ascending), "past" or "all" (sorted by start descending), and "show cancelled" (default off). Running events SHALL be marked.

#### Scenario: Default filter
- **GIVEN** an event that ended yesterday, a cancelled event tomorrow and a scheduled event tomorrow
- **WHEN** an authorized user opens the view "Manage"
- **THEN** only the scheduled event tomorrow is listed

#### Scenario: Show cancelled
- **GIVEN** the same events
- **WHEN** the user turns on "show cancelled"
- **THEN** both events tomorrow are listed and the cancelled one shows its reason

### Requirement: History on the event page
`/events/{id}` SHALL list the event's history entries newest first, each with time, acting user and a summary ("interval and resources changed"). Selecting a change entry SHALL show each changed field as lines like the booking history: unchanged lines plain, removed lines marked with "−", added lines marked with "+". Resources SHALL use one line per resource with mode and, if not all, the number of instances.

#### Scenario: Show a resource change
- **GIVEN** a history entry where the event blocked 2 instances of "Prusa MK4" before and all instances after
- **WHEN** the user selects the entry
- **THEN** "− Blocks: Prusa MK4 (2 instances)" is shown as removed and "+ Blocks: Prusa MK4" as added

### Requirement: Sort and search the event list
The view "Manage" SHALL be sortable by name, period (by start), resources, registered participants, fee or responsible user. A search field SHALL filter the loaded events by name, resources and responsible user, case-insensitive.

#### Scenario: Sort by name
- **GIVEN** upcoming events "Resin workshop" and "Laser introduction"
- **WHEN** the user sorts the view "Manage" by name
- **THEN** "Laser introduction" is listed first

