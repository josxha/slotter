## MODIFIED Requirements

### Requirement: Payment mark
For registrations with a fee above 0, a user with "Manage events" SHALL mark the open amount as paid manually (with optional payment details, see bookings, "Manual payment") or as not paid, with time and acting user, unless it is charged to a budget; a charged registration SHALL be "paid via <budget>" (see budgets). Payments from the wallet SHALL count as for bookings (see wallets). The system SHALL NOT collect payments.

#### Scenario: Paid at the desk
- **GIVEN** "jdoe" registered for a workshop with fee 20.00
- **WHEN** "assistant" marks the fee as paid
- **THEN** the participant list shows "jdoe" as paid

#### Scenario: Charged registration
- **GIVEN** "jdoe" registered for a workshop with fee 20.00 charged to "Drone prototype"
- **WHEN** "assistant" tries to mark the fee as paid
- **THEN** the change is rejected and the participant list shows "paid via Drone prototype"

#### Scenario: Rest of a fee partly paid from the wallet
- **GIVEN** "jdoe" registered for a workshop with fee 20.00 with 15.00 paid via wallet
- **WHEN** "assistant" marks the fee as paid with payment details "Card 7731"
- **THEN** the participant list shows "jdoe" as paid with 15.00 from the wallet and 5.00 manual
