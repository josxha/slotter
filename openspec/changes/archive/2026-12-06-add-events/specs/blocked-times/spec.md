## ADDED Requirements

### Requirement: Blocked times of events
A scheduled event SHALL have one blocked time per blocked resource with the event's period, occupied instances and the event name as reason (see events). These blocked times SHALL be created, changed and removed only together with their event, and SHALL NOT be recorded as blocked time events. Changing, ending or deleting them as blocked times SHALL be rejected.

#### Scenario: Edit an event's blocked time
- **GIVEN** the event "Laser cutter introduction" occupies "Laser cutter"
- **WHEN** an authorized user tries to change its blocked time through the blocked time functions
- **THEN** the change is rejected with "this blocked time belongs to an event"

#### Scenario: Event cancelled
- **GIVEN** the same event
- **WHEN** the event is cancelled
- **THEN** its blocked time no longer exists and no "blocked time deleted" entry is recorded
