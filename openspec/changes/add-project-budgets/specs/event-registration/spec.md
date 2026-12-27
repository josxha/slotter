## MODIFIED Requirements

### Requirement: Payment mark
For registrations with a fee above 0, a user with "Manage events" SHALL mark the fee as paid or not paid, with time and acting user, unless it is charged to a project; a charged registration SHALL be "paid via <project>" (see projects). The system SHALL NOT collect payments.

#### Scenario: Paid at the desk
- **GIVEN** "jdoe" registered for a workshop with fee 20.00
- **WHEN** "assistant" marks the fee as paid
- **THEN** the participant list shows "jdoe" as paid

#### Scenario: Charged registration
- **GIVEN** "jdoe" registered for a workshop with fee 20.00 charged to "Drone prototype"
- **WHEN** "assistant" tries to mark the fee as paid
- **THEN** the change is rejected and the participant list shows "paid via Drone prototype"

### Requirement: Registering again
Registering again after a cancellation SHALL replace answers, fee, language, reminder flag, project and purpose and the paid and completed marks of the earlier registration. The event log SHALL keep the earlier registration and cancellation.

#### Scenario: Paid, cancelled and registered again
- **GIVEN** "jdoe" was marked as paid and then cancelled the registration
- **WHEN** "jdoe" registers again
- **THEN** the registration of "jdoe" is not marked as paid

#### Scenario: Registered again without a project
- **GIVEN** "jdoe" registered with fee 20.00 charged to "Drone prototype" and then cancelled
- **WHEN** "jdoe" registers again without choosing a project
- **THEN** the registration of "jdoe" is not paid and "Drone prototype" no longer counts the 20.00
