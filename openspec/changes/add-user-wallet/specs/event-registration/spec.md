## MODIFIED Requirements

### Requirement: Payment mark
For registrations with a fee above 0, a user with "Manage events" SHALL mark the fee as paid or not paid, with time and acting user, unless it is charged to a budget or paid via wallet; a charged registration SHALL be "paid via <budget>" (see budgets), a registration paid from the wallet "paid via wallet" and a refunded one "refunded to wallet" (see wallets). The system SHALL NOT collect payments.

#### Scenario: Paid at the desk
- **GIVEN** "jdoe" registered for a workshop with fee 20.00
- **WHEN** "assistant" marks the fee as paid
- **THEN** the participant list shows "jdoe" as paid

#### Scenario: Charged registration
- **GIVEN** "jdoe" registered for a workshop with fee 20.00 charged to "Drone prototype"
- **WHEN** "assistant" tries to mark the fee as paid
- **THEN** the change is rejected and the participant list shows "paid via Drone prototype"

#### Scenario: Registration paid via wallet
- **GIVEN** "jdoe" registered for a workshop with fee 20.00 paid via wallet
- **WHEN** "assistant" tries to mark the fee as not paid
- **THEN** the change is rejected and the participant list shows "paid via wallet"
