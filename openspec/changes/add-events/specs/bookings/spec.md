## ADDED Requirements

### Requirement: Bookings of events
A booking of an event SHALL contain one resource, the event period and a link to the event. It SHALL be checked only for the instance limit, not for access, self-booking, slots, opening hours or minimum duration. Its price SHALL be 0. It SHALL be created, changed and cancelled only through its event, with history entries, and SHALL NOT be recorded as booking events.

#### Scenario: Cancel an event booking directly
- **GIVEN** the event "Laser cutter introduction" uses "Laser cutter" with responsible "assistant"
- **WHEN** "assistant" tries to cancel the booking from the booking pages
- **THEN** the cancellation is rejected with "this booking belongs to an event"

#### Scenario: Event moved
- **GIVEN** the same event Monday 09:45–11:15
- **WHEN** the event is moved to Tuesday 09:45–11:15
- **THEN** its booking has the interval Tuesday 09:45–11:15 and a history entry "changed"

#### Scenario: No permission needed
- **GIVEN** "Laser cutter" is restricted to role "Laser" and "assistant" does not hold it
- **WHEN** an event using "Laser cutter" with responsible "assistant" is saved
- **THEN** the booking for "assistant" is saved
