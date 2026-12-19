## REMOVED Requirements

### Requirement: Change and cancellation emails
**Reason**: Replaced by "Emails on change and cancellation" to rename scenarios to the term "block".
**Migration**: See "Emails on change and cancellation"; the rules are unchanged.

## ADDED Requirements

### Requirement: Emails on change and cancellation
After a booking is changed or cancelled, the system SHALL send an email to the user the booking is for with the new state (change) or the cancelled booking (cancellation), the acting user if different from the recipient, and a link to the booking details page. A cancellation caused by a block SHALL also state its period and reason. If the start changed, the reminder SHALL be sent again for the new start under the same rules as for a new booking.

#### Scenario: Cancelled by staff
- **WHEN** "assistant" cancels the booking of "jdoe"
- **THEN** "jdoe" receives an email that "assistant" cancelled the booking

#### Scenario: Cancelled because of a block
- **WHEN** "assistant" saves a block for "Laser cutter" with reason "Out of order" and cancels the conflicting booking of "jdoe"
- **THEN** "jdoe" receives an email that "assistant" cancelled the booking, with the period and "Out of order"

#### Scenario: Start moved
- **GIVEN** a booking for Tuesday 13:00 whose reminder was sent Monday 13:00
- **WHEN** "assistant" moves it Monday 15:00 to Thursday 13:00
- **THEN** a reminder is sent Wednesday 13:00
