## MODIFIED Requirements

### Requirement: Emails to the responsible user
The responsible user SHALL get an email when another user creates an event with them as responsible or changes the responsible user to them, and when another user cancels their event. The email SHALL contain name, period, resources, the acting user and, on cancellation, the reason. Its link SHALL open the event for recipients with "Manage events" and the bookings page otherwise. A failed delivery SHALL NOT undo the operation.

#### Scenario: Assigned by someone else
- **WHEN** "admin" creates an event with responsible "assistant"
- **THEN** "assistant" receives an email naming the event, the period and "admin"

#### Scenario: Own event
- **WHEN** "assistant" creates an event with responsible "assistant"
- **THEN** no email is sent

#### Scenario: Cancelled by someone else
- **WHEN** "admin" cancels the event of "assistant" with reason "Trainer ill"
- **THEN** "assistant" receives an email naming the event and "Trainer ill"
