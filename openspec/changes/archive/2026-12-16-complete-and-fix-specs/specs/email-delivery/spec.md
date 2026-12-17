## MODIFIED Requirements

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

