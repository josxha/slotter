# booking-emails Specification

## Purpose

Confirmation, reminder, change and cancellation emails to the user a booking is for.

## Requirements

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

### Requirement: Booking reminder
`Bookings:ReminderLeadMinutes` (default 1440; 0 disables reminders) SHALL set how long before the start a reminder is sent. A booking SHALL have a flag "send reminder", default on, set by the booking user. The system SHALL send the reminder to the user the booking is for once the lead time is reached and before the start, at most once per booking. If the booking is created after its reminder time, no reminder SHALL be sent.

#### Scenario: Reminder the day before
- **GIVEN** lead time 1440 and a booking with reminder for Tuesday 13:00, created Monday 09:00
- **WHEN** it is Monday 13:00
- **THEN** the user receives a reminder for the booking, and no further reminder later

#### Scenario: Booked shortly before the start
- **GIVEN** lead time 1440
- **WHEN** "jdoe" books Monday 15:00 at Monday 13:00
- **THEN** no reminder is sent

#### Scenario: Reminder switched off
- **GIVEN** a booking with "send reminder" off
- **WHEN** its reminder time is reached
- **THEN** no reminder is sent

#### Scenario: Cancelled while reminders are sent
- **GIVEN** two bookings are due for a reminder
- **WHEN** staff cancel the second booking while the reminder for the first is sent
- **THEN** no reminder is sent for the second booking

#### Scenario: Server was down at the reminder time
- **GIVEN** a booking for Tuesday 13:00 with lead time 1440 and the application stopped Monday 12:00–14:00
- **WHEN** the application starts Monday 14:00
- **THEN** the reminder is sent within one minute

### Requirement: Booking email language and links
Booking emails SHALL be rendered in the recipient's language (see account-language, "Email language"). A booking SHALL store the UI language of the request that created it, used for recipients without a preferred language, falling back to English. Links SHALL use the instance URL `App:PublicUrl`. Values inserted into the HTML body SHALL be HTML-encoded.

#### Scenario: German booking
- **GIVEN** "jdoe" has no preferred language
- **AND** "jdoe" books with German UI
- **WHEN** the confirmation and later the reminder are sent
- **THEN** both are in German

#### Scenario: Preferred language wins
- **GIVEN** "jdoe" has the preferred language English
- **AND** "jdoe" books with German UI
- **WHEN** the reminder is sent
- **THEN** the reminder is English

### Requirement: No booking emails while email is disabled
With `Email:Enabled` false, no confirmation or reminder SHALL be sent, and reminders that became due while disabled SHALL NOT be sent after enabling email.

#### Scenario: Email disabled
- **GIVEN** `Email:Enabled` is false
- **WHEN** "jdoe" books
- **THEN** the booking is saved and no email is sent

### Requirement: No booking emails for event bookings
Bookings of events SHALL get no confirmation, reminder, change or cancellation email. The responsible user is informed by the event emails (see events).

#### Scenario: Event saved
- **WHEN** "admin" saves an event using "Laser cutter" with responsible "assistant"
- **THEN** "assistant" receives the event email and no booking confirmation

### Requirement: Emails on change and cancellation
After a booking is changed or cancelled, the system SHALL send an email to the user the booking is for with the new state (change) or the cancelled booking (cancellation), the acting user if different from the recipient, and a link to the booking details page. A cancellation caused by a block SHALL also state its period and reason. If the start changed, the reminder SHALL be sent again for the new start under the same rules as for a new booking.

#### Scenario: Cancelled by staff
- **WHEN** "assistant" cancels the booking of "jdoe"
- **THEN** "jdoe" receives an email that "assistant" cancelled the booking

#### Scenario: Cancelled because of a block
- **GIVEN** the booking of "jdoe" conflicts with a block for "Laser cutter" with reason "Out of order"
- **WHEN** "assistant" cancels it from the block
- **THEN** "jdoe" receives an email that "assistant" cancelled the booking, with the period and "Out of order"

#### Scenario: Start moved
- **GIVEN** a booking for Tuesday 13:00 whose reminder was sent Monday 13:00
- **WHEN** "assistant" moves it Monday 15:00 to Thursday 13:00
- **THEN** a reminder is sent Wednesday 13:00
