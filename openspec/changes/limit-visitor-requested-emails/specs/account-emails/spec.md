## ADDED Requirements

### Requirement: Limit emails requested without sign-in
Each account SHALL get at most one email per hour of each of these kinds: registration attempt (see local-accounts, "Registration with a used email"), confirmation email requested at `/account/resend-email-confirmation`, and password reset. The hour SHALL start with the last email of that kind that was sent, also if delivery failed. Further requests within the hour SHALL show the same page and message and SHALL NOT send an email. The confirmation email sent at registration SHALL NOT count.

#### Scenario: Repeated registration with a used email
- **GIVEN** an account with email "ben@example.org"
- **AND** a visitor registered "ben@example.org" 59 minutes ago
- **WHEN** a visitor registers "BEN@example.org"
- **THEN** no account is created, the confirmation page is shown and "ben@example.org" gets no email

#### Scenario: Repeated password reset
- **GIVEN** "anna@example.com" requested a password reset 59 minutes ago
- **WHEN** "anna@example.com" requests a password reset
- **THEN** no email is sent and the page shows the same confirmation message

#### Scenario: Password reset an hour later
- **GIVEN** "anna@example.com" requested a password reset 60 minutes ago
- **WHEN** "anna@example.com" requests a password reset
- **THEN** an email with a reset link is sent to "anna@example.com"

#### Scenario: Repeated confirmation request
- **GIVEN** the unconfirmed account "anna@example.com" requested a new confirmation email 59 minutes ago
- **WHEN** "anna@example.com" requests a new confirmation email
- **THEN** no email is sent and the page shows the same confirmation message

#### Scenario: Confirmation request right after registration
- **GIVEN** "anna@example.com" registered 1 minute ago
- **WHEN** "anna@example.com" requests a new confirmation email
- **THEN** a confirmation email with a link to `/account/confirm-email` is sent to "anna@example.com"

#### Scenario: Kinds are limited separately
- **GIVEN** "anna@example.com" requested a password reset 1 minute ago
- **WHEN** a visitor registers "anna@example.com"
- **THEN** no account is created, the confirmation page is shown and "anna@example.com" gets an email about the attempt
