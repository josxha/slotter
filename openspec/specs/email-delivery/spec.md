# email-delivery Specification

## Purpose

Sends email over SMTP for all Slotter features, configured by the operator, and makes delivery failures visible in the event log.

## Requirements

### Requirement: SMTP configuration
The system SHALL read email settings from configuration section `Email`: `Enabled`, `Host`, `Port`, `Security`, `UserName`, `Password`, `FromAddress`, `FromName`, `TimeoutSeconds`. The system SHALL authenticate only when `UserName` is set. Defaults: `Enabled` false, `Port` 587, `Security` `StartTls`, `FromName` "Slotter", `TimeoutSeconds` 30.

#### Scenario: No authentication
- **GIVEN** `Email:UserName` is empty
- **WHEN** an email is sent
- **THEN** the system does not authenticate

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
The system SHALL provide one service to send an email with one recipient, a subject, an HTML body and a plain-text body. Sender address and name SHALL come from configuration. The service SHALL send immediately and return whether the server accepted the message. It SHALL NOT throw for delivery errors (connection, TLS, authentication, rejected recipient, timeout); it SHALL throw only on cancellation.

#### Scenario: Message accepted
- **WHEN** a feature sends an email to "anna@example.com" and the server accepts it
- **THEN** the service returns success and the server received one message from the configured sender with both HTML and plain-text parts

#### Scenario: Server unreachable
- **GIVEN** the SMTP server is not reachable
- **WHEN** a feature sends an email
- **THEN** the service returns failure after at most `TimeoutSeconds` and does not throw

### Requirement: Delivery failures
When a delivery fails, the system SHALL log the error with the exception and SHALL record event `Email.DeliveryFailed` with level Error. The event SHALL name the recipient (the user, if the address belongs to one, else the address), the email type and the failure reason (exception type and message, without credentials). The operation that triggered the email SHALL NOT fail because of the delivery. The system SHALL NOT retry.

#### Scenario: Failed confirmation email
- **GIVEN** the SMTP server rejects the login
- **WHEN** "anna@example.com" registers
- **THEN** the account is created
- **AND** an Error event "Email to anna@example.com could not be sent" with email type "ConfirmEmail" and the reason is stored

### Requirement: Email disabled
When `Email:Enabled` is false, the system SHALL NOT open SMTP connections. Sending SHALL return failure, log at Information level and record no event. Outside the Development environment, startup SHALL log a warning that email is disabled.

#### Scenario: Disabled
- **GIVEN** `Email:Enabled` is false
- **WHEN** a feature sends an email
- **THEN** no connection is opened, the service returns failure and no event is recorded

### Requirement: Development mail server
`compose.yaml` (test operation) SHALL start a Mailpit container next to Slotter and configure Slotter to send to it without encryption and without authentication. Mailpit's web UI SHALL be reachable on port 8025 of the host.

#### Scenario: Mail visible in Mailpit
- **GIVEN** the stack is started with `docker compose up`
- **WHEN** a user registers
- **THEN** the confirmation email appears in the Mailpit web UI
