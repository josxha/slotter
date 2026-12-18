## MODIFIED Requirements

### Requirement: Booking confirmation
After a booking is saved, the system SHALL send a confirmation email to the user the booking is for. It SHALL contain the resource with its option values, the interval, the total price, the note, the booking attribute values, the booking user if different from the recipient, and a link to the booking details page. It SHALL be sent whether or not a reminder is requested. A failed delivery SHALL NOT undo the booking.

#### Scenario: Confirmation for oneself
- **WHEN** "jdoe" books "Prusa MK4" with "PLA" Monday 13:00–14:30
- **THEN** "jdoe" receives an email naming "Prusa MK4", "PLA", the interval, the price and a link to the booking

#### Scenario: Booked by someone else
- **WHEN** "assistant" books "Laser cutter" for "jdoe"
- **THEN** the email to "jdoe" states that "assistant" made the booking

#### Scenario: Delivery fails
- **GIVEN** the SMTP server is not reachable
- **WHEN** "jdoe" books "Laser cutter"
- **THEN** the booking exists and an event "email could not be sent" with type "BookingConfirmation" is recorded
