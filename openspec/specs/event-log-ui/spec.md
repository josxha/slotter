# event-log-ui Specification

## Purpose

Lets users with the matching permission view and filter the event log in the administration area, in English and German.

## Requirements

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

### Requirement: Event list
The page SHALL list events newest first, 50 per page, with time in the configured local time zone, level, category, event text, actor and affected object. Event texts SHALL be shown in the user's language.

#### Scenario: Paging
- **GIVEN** 120 events
- **WHEN** the page opens
- **THEN** the 50 newest events are shown and paging offers 3 pages

#### Scenario: German text
- **WHEN** a user with language German views a "member added" event
- **THEN** the event text is German and contains the role and user names

### Requirement: Filter events
The page SHALL filter by time range (from and to date, inclusive, local time zone), user, category and minimum level. Filters SHALL combine with AND. The user filter SHALL match events where the user is actor or affected user.

#### Scenario: Filter by user
- **GIVEN** "anna" added "ben" to a role and "ben" signed in
- **WHEN** the list is filtered by user "ben"
- **THEN** both events are shown

#### Scenario: Filter by time range and level
- **WHEN** the list is filtered from 2026-12-01 to 2026-12-02 and minimum level Warning
- **THEN** only Warning and Error events from 1 to 2 December (local time) are shown

#### Scenario: No match
- **WHEN** no event matches the filters
- **THEN** a "no events" message is shown

### Requirement: Event details
Each entry SHALL expand to show all stored details, through a button reachable by keyboard that states whether the entry is expanded, or by clicking the row. The page SHALL be read-only: events cannot be edited or deleted in the UI.

#### Scenario: Expand entry
- **WHEN** the user expands a "role permissions changed" entry
- **THEN** the added and removed permissions are shown
