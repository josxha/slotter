## ADDED Requirements

### Requirement: No booking emails for event bookings
Bookings of events SHALL get no confirmation, reminder, change or cancellation email. The responsible user is informed by the event emails (see events).

#### Scenario: Event saved
- **WHEN** "admin" saves an event using "Laser cutter" with responsible "assistant"
- **THEN** "assistant" receives the event email and no booking confirmation
