## MODIFIED Requirements

### Requirement: Event list
For users with "Manage events" `/events` SHALL offer a second view "Manage" listing events with name, start, end, used and blocked resources with instances if not all, places, registered participants, users on the waiting list, fee, responsible user and status. Filters: period "current and upcoming" (default, sorted by start ascending), "past" or "all" (sorted by start descending), and "show cancelled" (default off). Running events SHALL be marked.

#### Scenario: Default filter
- **GIVEN** an event that ended yesterday, a cancelled event tomorrow and a scheduled event tomorrow
- **WHEN** an authorized user opens the view "Manage"
- **THEN** only the scheduled event tomorrow is listed

#### Scenario: Show cancelled
- **GIVEN** the same events
- **WHEN** the user turns on "show cancelled"
- **THEN** both events tomorrow are listed and the cancelled one shows its reason

#### Scenario: Waiting users in the list
- **GIVEN** a full event tomorrow with 2 users on the waiting list
- **WHEN** an authorized user opens the view "Manage"
- **THEN** the event shows 2 users on the waiting list
