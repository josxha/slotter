## MODIFIED Requirements

### Requirement: Registration with a used email
If the email is already used by another account as user name or email, registration SHALL NOT create an account and SHALL NOT reveal that the address is in use: the same confirmation page SHALL be shown, and the address SHALL get an email that a registration was attempted. The account SHALL get at most one such email per hour; further attempts within the hour after the last email SHALL show the same confirmation page and send no email.

#### Scenario: Register with a used email
- **GIVEN** an account with email "ben@example.org"
- **WHEN** a visitor registers "BEN@example.org"
- **THEN** no account is created, the confirmation page is shown and "ben@example.org" gets an email about the attempt

#### Scenario: Repeated registration with a used email
- **GIVEN** an account with email "ben@example.org"
- **AND** a visitor registered "ben@example.org" 59 minutes ago
- **WHEN** a visitor registers "BEN@example.org"
- **THEN** no account is created, the confirmation page is shown and "ben@example.org" gets no email

#### Scenario: Registration with a used email an hour later
- **GIVEN** an account with email "ben@example.org"
- **AND** a visitor registered "ben@example.org" 60 minutes ago
- **WHEN** a visitor registers "BEN@example.org"
- **THEN** no account is created, the confirmation page is shown and "ben@example.org" gets an email about the attempt
