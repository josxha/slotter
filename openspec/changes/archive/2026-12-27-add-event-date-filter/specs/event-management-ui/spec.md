## MODIFIED Requirements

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
