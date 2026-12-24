# email-delivery Specification

## Purpose

Sends email over SMTP for all Slotter features, configured by the operator, and makes delivery failures visible in the event log.

## Requirements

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

### Requirement: Connection security
`Email:Security` SHALL accept `None` (plain SMTP), `StartTls` (upgrade with STARTTLS, fail if the server does not offer it) and `Ssl` (TLS from connect, implicit TLS).

#### Scenario: Implicit TLS
- **GIVEN** `Email:Security` is `Ssl` and `Email:Port` is 465
- **WHEN** an email is sent
- **THEN** the connection is encrypted from the first byte

#### Scenario: STARTTLS not offered
- **GIVEN** `Email:Security` is `StartTls` and the server does not offer STARTTLS
- **WHEN** an email is sent
- **THEN** nothing is sent and the delivery counts as failed

### Requirement: Configuration validation
When `Email:Enabled` is true, startup SHALL fail if `Host` or `FromAddress` is empty, `FromAddress` is not a valid address, the instance URL `App:PublicUrl` is not an absolute http(s) URL, `Port` is outside 1–65535 or `TimeoutSeconds` is outside 1–300.

#### Scenario: Missing host
- **GIVEN** `Email:Enabled` is true and `Email:Host` is empty
- **WHEN** the application starts
- **THEN** startup fails with a message naming `Email:Host`

#### Scenario: Undefined security value
- **GIVEN** `Email:Security` is `3`
- **WHEN** the application starts
- **THEN** startup fails with a message naming `Email:Security`

### Requirement: Sending API
Every email SHALL have one recipient, a subject, an HTML body and a plain-text body. Sender address and name SHALL come from configuration. Emails SHALL be sent immediately; the feature that sends one SHALL learn whether the server accepted it. Delivery errors (connection, TLS, authentication, rejected recipient, timeout) SHALL NOT make the feature fail.

#### Scenario: Message accepted
- **WHEN** a feature sends an email to "anna@example.com" and the server accepts it
- **THEN** the feature learns that it was sent and the server received one message from the configured sender with both HTML and plain-text parts

#### Scenario: Server unreachable
- **GIVEN** the SMTP server is not reachable
- **WHEN** a feature sends an email
- **THEN** the feature learns after at most `TimeoutSeconds` that the email was not sent, and continues

### Requirement: Delivery failures
When a delivery fails, the system SHALL write the error to the technical log and SHALL record the event "email could not be sent" with level Error. The event SHALL name the recipient (the user, if the address belongs to one, else the address), the email type and the failure reason (without credentials). The operation that triggered the email SHALL NOT fail because of the delivery. The system SHALL NOT retry.

#### Scenario: Failed confirmation email
- **GIVEN** the SMTP server rejects the login
- **WHEN** "anna@example.com" registers
- **THEN** the account is created
- **AND** an Error event "Email to anna@example.com could not be sent" with email type "ConfirmEmail" and the reason is stored

### Requirement: Email disabled
When `Email:Enabled` is false, the system SHALL NOT open SMTP connections. Features SHALL learn that the email was not sent; the technical log SHALL note it at Information level and no event SHALL be recorded. Outside the Development environment, startup SHALL log a warning that email is disabled.

#### Scenario: Disabled
- **GIVEN** `Email:Enabled` is false
- **WHEN** a feature sends an email
- **THEN** no connection is opened, the feature learns that the email was not sent and no event is recorded
