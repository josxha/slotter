## MODIFIED Requirements

### Requirement: SMTP configuration
The system SHALL read email settings from configuration section `Email`: `Enabled`, `Host`, `Port`, `Security`, `UserName`, `Password`, `FromAddress`, `FromName`, `TimeoutSeconds`. The system SHALL authenticate only when `UserName` is set. Defaults: `Enabled` false, `Port` 587, `Security` `StartTls`, `FromName` the instance name (`App:Name`), `TimeoutSeconds` 30.

#### Scenario: No authentication
- **GIVEN** `Email:UserName` is empty
- **WHEN** an email is sent
- **THEN** the system does not authenticate

#### Scenario: Sender name from the instance name
- **GIVEN** `App:Name` is "Lab booking"
- **AND** `Email:FromName` is not set
- **WHEN** an email is sent
- **THEN** the sender name is "Lab booking"
