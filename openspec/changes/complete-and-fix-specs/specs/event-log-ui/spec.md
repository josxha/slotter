## MODIFIED Requirements

### Requirement: Permission to view the event log
The permission catalog SHALL contain "View event log". The event log page `/event-log` SHALL require it. Users without it SHALL get the access denied page.

#### Scenario: User without permission
- **WHEN** a user without "View event log" opens the event log page
- **THEN** the access denied page is shown

#### Scenario: Administrator
- **WHEN** a member of Administrator opens the event log page
- **THEN** the event list is shown

