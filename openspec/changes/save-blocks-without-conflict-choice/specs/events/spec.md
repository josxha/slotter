## MODIFIED Requirements

### Requirement: Conflicting bookings of an event
When an event is created or changed, the system SHALL list the other bookings that are not cancelled, have not ended and, together with the event's used or blocked instances and all blocks, exceed the instances of a resource at some moment. The user SHALL choose per booking to keep or cancel it; the default SHALL be keep. Nothing SHALL be saved before this choice is confirmed. A kept booking SHALL remain valid.

#### Scenario: Booking in the period
- **GIVEN** "jdoe" has booked "Laser cutter" Monday 10:00–11:00
- **WHEN** an authorized user saves an event using "Laser cutter" Monday 09:45–11:15 and chooses cancel
- **THEN** the event is saved, the booking is cancelled and "jdoe" gets the cancellation email naming "Laser cutter introduction"

## ADDED Requirements

### Requirement: Cancel conflicting bookings of an event
Bookings chosen for cancellation SHALL be cancelled by the acting user when the event is saved, regardless of cancellation deadlines, with the same effects as any cancellation (history, event, email naming the event). Saving the event and cancelling SHALL succeed or fail together. If the conflicting bookings changed since they were listed, nothing SHALL be saved and the list SHALL be shown again.

#### Scenario: New booking before confirming
- **GIVEN** the list was shown with one booking
- **WHEN** "anna" books the resource in the event's period before the user confirms
- **THEN** nothing is saved and the list now contains both bookings
