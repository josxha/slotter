## MODIFIED Requirements

### Requirement: Instances limit concurrent bookings
At every moment of the interval, the number of bookings of a resource that overlap it, including the new one, plus the instances blocked by blocks (see blocks) SHALL NOT exceed the resource's number of instances. Two intervals SHALL overlap if each starts before the other ends; adjacent bookings SHALL NOT overlap. A violation SHALL name the resource and the time range of the conflicting bookings, or the period and reason of the block.

#### Scenario: Resource already booked
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 13:00–14:00
- **WHEN** "anna" books it Monday 13:30–14:30
- **THEN** the booking is rejected with "Laser cutter is already booked 13:00–14:00"

#### Scenario: Adjacent booking
- **GIVEN** the same booking
- **WHEN** "anna" books "Laser cutter" Monday 14:00–15:00
- **THEN** the booking is saved

#### Scenario: Second instance free
- **GIVEN** "Prusa MK4" with 2 instances is booked once Monday 13:00–14:00
- **WHEN** "anna" books it Monday 13:00–14:00
- **THEN** the booking is saved

#### Scenario: Instances full at one moment
- **GIVEN** "Prusa MK4" with 2 instances is booked 13:00–14:00 and 13:30–15:00
- **WHEN** "anna" books it 13:45–14:15
- **THEN** the booking is rejected

#### Scenario: Instances free at every moment
- **GIVEN** "Prusa MK4" with 2 instances is booked 13:00–14:00 and 14:00–15:00
- **WHEN** "anna" books it 13:30–14:30
- **THEN** the booking is saved

#### Scenario: Booking and blocked instance
- **GIVEN** "Prusa MK4" with 2 instances is booked 13:00–14:00 and 1 instance is blocked Monday 08:00–18:00 with reason "Maintenance"
- **WHEN** "anna" books it 13:30–14:30
- **THEN** the booking is rejected with "Prusa MK4 is blocked Monday 08:00–18:00: Maintenance"

#### Scenario: Concurrent requests for the last instance
- **GIVEN** "Laser cutter" with 1 instance is free Monday 13:00–14:00
- **WHEN** "jdoe" and "anna" save a booking for that interval at the same time
- **THEN** exactly one booking is saved and the other request reports the conflict

### Requirement: Bookings of events
A booking of an event SHALL contain one resource, the event period and a link to the event. It SHALL be checked against blocks and bookings of other events (see events, "Resources must be available") and, for the responsible user, for access, self-booking and opening hours; not for slots, minimum duration or options. Its price SHALL be 0. It SHALL be created, changed and cancelled only through its event, with history entries, and SHALL NOT be recorded as booking events.

#### Scenario: Cancel an event booking directly
- **GIVEN** the event "Laser cutter introduction" uses "Laser cutter" with responsible "assistant"
- **WHEN** "assistant" tries to cancel the booking from the booking pages
- **THEN** the cancellation is rejected with "this booking belongs to an event"

#### Scenario: Event moved
- **GIVEN** the same event Monday 09:45–11:15
- **WHEN** the event is moved to Tuesday 09:45–11:15
- **THEN** its booking has the interval Tuesday 09:45–11:15 and a history entry "changed"

#### Scenario: Responsible user without access
- **GIVEN** "Laser cutter" is restricted to role "Laser" and "assistant" does not hold it
- **WHEN** an event using "Laser cutter" with responsible "assistant" is saved
- **THEN** the save is rejected with "Laser cutter: no permission for this resource"

#### Scenario: Outside the responsible user's opening hours
- **GIVEN** "Laser cutter" is open Monday 12:00–20:00 for "assistant"
- **WHEN** an event using "Laser cutter" Monday 09:45–11:15 with responsible "assistant" is saved
- **THEN** the save is rejected with "Laser cutter: outside opening hours"

#### Scenario: Odd times inside opening hours
- **GIVEN** "Laser cutter" has 30-minute slots and "assistant" holds a role schedule open Monday 07:00–22:00
- **WHEN** an event using "Laser cutter" Monday 09:45–11:15 with responsible "assistant" is saved
- **THEN** the booking for "assistant" Monday 09:45–11:15 is saved
