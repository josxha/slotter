## ADDED Requirements

### Requirement: Awaiting payment on the event page
The event page SHALL show the user's own registration awaiting payment as "awaiting payment until <deadline>" with the open amount and how it can be paid (see payment-confirmation). The participant list SHALL mark participants awaiting payment with their deadline. "Registrations in my bookings" SHALL show the same state.

#### Scenario: Own registration awaiting payment
- **GIVEN** "jdoe" registered for a workshop with fee 20.00 and has no wallet balance
- **WHEN** "jdoe" opens the event page
- **THEN** the page shows "awaiting payment until" with the deadline and 20.00 open

#### Scenario: Participant list
- **GIVEN** "jdoe" is awaiting payment for a workshop
- **WHEN** an authorized user opens the participant list
- **THEN** "jdoe" is marked "awaiting payment" with the deadline
