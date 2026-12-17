## MODIFIED Requirements

### Requirement: Permission to view the event log
The permission catalog SHALL contain "View event log". The event log page `/event-log` SHALL require it. Users without it SHALL get the access denied page.

#### Scenario: User without permission
- **GIVEN** a user who holds every permission but not "View event log"
- **WHEN** the user opens `/event-log`
- **THEN** the access denied page is shown

#### Scenario: Administrator
- **WHEN** a member of Administrator opens the event log page
- **THEN** the event list is shown

### Requirement: Navigation entry
The administration menu SHALL show an "Event log" entry only to users with "View event log".

#### Scenario: Entry hidden
- **GIVEN** a user who holds every permission but not "View event log"
- **WHEN** the user opens `/`
- **THEN** the navigation has no "Event log" entry
