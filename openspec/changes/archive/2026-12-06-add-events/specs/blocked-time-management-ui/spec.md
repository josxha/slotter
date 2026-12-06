## MODIFIED Requirements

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

### Requirement: End now and delete from the UI
The list and the form SHALL offer "end now" for running blocked times and "delete" with confirmation for every blocked time. Blocked times of events SHALL offer neither and SHALL NOT open in the form.

#### Scenario: Delete
- **WHEN** the user deletes a blocked time and confirms
- **THEN** it is no longer listed

#### Scenario: Blocked time of an event
- **GIVEN** the event "Laser cutter introduction" is running
- **WHEN** an authorized user opens `/blocked-times`
- **THEN** its row offers neither "end now" nor "delete"
