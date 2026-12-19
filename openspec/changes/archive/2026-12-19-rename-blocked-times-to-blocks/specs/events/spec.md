## RENAMED Requirements

- FROM: `### Requirement: Blocked resources are blocked times`
- TO: `### Requirement: Blocked resources are blocks`

## MODIFIED Requirements

### Requirement: Blocked resources are blocks
For each blocked resource the system SHALL keep a block with the event period, the blocked instances and the event name as reason (see blocks, "Blocks of events"). Blocked resources SHALL NOT count as usage.

#### Scenario: Printer blocked during a workshop
- **GIVEN** an event "3D printing workshop" blocks all instances of "Prusa MK4" Monday 14:00–17:00
- **WHEN** "jdoe" books "Prusa MK4" Monday 15:00–16:00
- **THEN** the booking is rejected with "Prusa MK4 is blocked Monday 14:00–17:00: 3D printing workshop"

### Requirement: Resources must be available
Saving an event SHALL be rejected if, at some moment, the instances it uses or blocks of a resource plus the instances blocked by blocks and occupied by other scheduled events exceed its instances. The message SHALL name the resource and each blocking block (period and reason) or event (name). Other bookings SHALL NOT cause this rejection.

#### Scenario: Machine out of order
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order"
- **WHEN** an event using "Laser cutter" Monday 09:45–11:15 is saved
- **THEN** the save is rejected with "Laser cutter is blocked Monday 08:00–18:00: Out of order"

#### Scenario: Second event at the same time
- **GIVEN** an event "Workshop A" uses "Laser cutter" Monday 09:00–12:00
- **WHEN** an event "Workshop B" blocking "Laser cutter" Monday 11:00–13:00 is saved
- **THEN** the save is rejected naming "Workshop A"

### Requirement: Conflicting bookings of an event
When an event is created or changed, the other bookings that conflict with its used or blocked instances SHALL be listed and handled as for blocks (see blocks): keep or cancel per booking, default keep, nothing saved before the choice is confirmed, cancelled bookings get the cancellation email naming the event. A kept booking SHALL remain valid.

#### Scenario: Booking in the period
- **GIVEN** "jdoe" has booked "Laser cutter" Monday 10:00–11:00
- **WHEN** an authorized user saves an event using "Laser cutter" Monday 09:45–11:15 and chooses cancel
- **THEN** the event is saved, the booking is cancelled and "jdoe" gets the cancellation email naming "Laser cutter introduction"

### Requirement: Cancel an event
An authorized user SHALL cancel a scheduled event before its end with a required reason (at most 500 characters). Cancelling SHALL set the status to "cancelled" with reason, time and acting user, SHALL cancel the event's bookings and SHALL remove its blocks. A cancelled event SHALL NOT be changed or cancelled again.

#### Scenario: Cancel an introduction
- **GIVEN** a scheduled event using "Laser cutter" Monday 09:45–11:15
- **WHEN** an authorized user cancels it with reason "Trainer ill"
- **THEN** the event shows "cancelled: Trainer ill" and "jdoe" can book "Laser cutter" Monday 10:00–11:00

#### Scenario: Missing reason
- **WHEN** an event is cancelled with an empty reason
- **THEN** the cancellation is rejected with a message at the reason
