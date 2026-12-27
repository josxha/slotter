## MODIFIED Requirements

### Requirement: Events overview for participants
`/events` SHALL list for every signed-in user the scheduled events that have not ended and that the user may view (see event-registration, "Viewing an event") apart from those only visible through "Manage events", sorted by start, with name, period, fee, free places, "registered" for own registrations and "waiting list" with position for own waiting-list entries. Filters: period from and to (default from today, open end) and a search text on name and description.

#### Scenario: Default period shown
- **WHEN** "jdoe" opens `/events`
- **THEN** the filter "from" shows today and the filter "to" is empty

#### Scenario: Search an introduction
- **GIVEN** "Laser cutter introduction" and "3D printing workshop" are open for all signed-in users
- **WHEN** "jdoe" searches "laser"
- **THEN** only "Laser cutter introduction" is listed

#### Scenario: Restricted event hidden
- **GIVEN** "Advanced 3D printing" is restricted to "3D printing basics" and "jdoe" does not hold it
- **WHEN** "jdoe" opens `/events`
- **THEN** "Advanced 3D printing" is not listed

#### Scenario: Own waiting-list entry
- **GIVEN** "jdoe" is on the waiting list of "Laser cutter introduction" at position 2
- **WHEN** "jdoe" opens `/events`
- **THEN** "Laser cutter introduction" shows "waiting list" with position 2
