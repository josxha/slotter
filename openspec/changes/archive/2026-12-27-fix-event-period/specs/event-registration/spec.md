## MODIFIED Requirements

### Requirement: Registration emails
The participant SHALL get an email when registering (name, period, description, fee, answers, link to the event page), when removed (with reason) and when the event is cancelled (with reason). The responsible user SHALL get an email when someone registers or cancels their own registration (name of the participant, free places). A failed delivery SHALL NOT undo the operation.

#### Scenario: Confirmation and notice
- **GIVEN** "assistant" is responsible for "Laser cutter introduction"
- **WHEN** "jdoe" registers
- **THEN** "jdoe" receives a confirmation and "assistant" receives a notice naming "jdoe"

#### Scenario: Event moved
- **GIVEN** "jdoe" is registered for an event Monday 09:45–11:15
- **WHEN** an authorized user tries to move the event to Tuesday 09:45–11:15
- **THEN** "jdoe" receives no email

### Requirement: Registration reminder
The system SHALL send a reminder to each registered participant with "send reminder" on, with the lead time `Bookings:ReminderLeadMinutes`, under the same rules as booking reminders (see booking-emails, "Booking reminder").

#### Scenario: Reminder the day before
- **GIVEN** lead time 1440 and "jdoe" registered Monday 09:00 for an event Tuesday 13:00
- **WHEN** it is Monday 13:00
- **THEN** "jdoe" receives a reminder for the event
