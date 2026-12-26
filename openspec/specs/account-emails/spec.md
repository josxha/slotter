# account-emails Specification

## Purpose

Account-related emails (address confirmation, password reset, invitation) with localized templates, and how registration uses them.

## Requirements

### Requirement: Account email templates
Each account email SHALL have a subject, text and an action link label in English and German. The email SHALL be rendered in the recipient's language (see account-language, "Email language"). Values inserted into the HTML body (names, links) SHALL be HTML-encoded. The HTML body SHALL contain the action as a link; the plain-text body SHALL contain the full URL.

#### Scenario: German confirmation
- **GIVEN** the UI language is German
- **WHEN** a user registers
- **THEN** the confirmation email has a German subject and text

#### Scenario: Password reset in the preferred language
- **GIVEN** "jdoe" has the preferred language English
- **AND** the UI language is German
- **WHEN** a password reset is requested for "jdoe"
- **THEN** the password reset email to "jdoe" is English

#### Scenario: Name with markup
- **WHEN** an invitation is sent to a user with first name "<b>Ann</b>"
- **THEN** the HTML body shows the name as text, not as markup

### Requirement: Links use the instance URL
Every link in an account email SHALL use the instance URL `App:PublicUrl` with the path and query of the target page. The request's Host header SHALL NOT influence links.

#### Scenario: Forged Host header
- **GIVEN** `App:PublicUrl` is `https://slotter.example.org/`
- **WHEN** a password reset is requested with Host header `attacker.example`
- **THEN** the reset link in the email points to `https://slotter.example.org/account/reset-password`

### Requirement: Email confirmation
The system SHALL send a confirmation email with a link to confirm the address when a user registers, requests a new confirmation email, or changes the email address. With email enabled, the registration confirmation page SHALL only tell the user to check the mailbox and SHALL NOT show the link. With email disabled, the page SHALL show the confirmation link only in the Development environment; otherwise it SHALL show the same text as with email enabled.

#### Scenario: Registration with email enabled
- **GIVEN** email is enabled
- **WHEN** "anna@example.com" registers
- **THEN** a confirmation email with a link to `/account/confirm-email` is sent to "anna@example.com"
- **AND** the confirmation page shows "check your email" without a link

#### Scenario: Registration with email disabled in Development
- **GIVEN** email is disabled and the environment is Development
- **WHEN** "anna@example.com" registers
- **THEN** the confirmation page shows the confirmation link

#### Scenario: Registration with email disabled in Production
- **GIVEN** email is disabled and the environment is Production
- **WHEN** "anna@example.com" registers
- **THEN** the confirmation page shows no link

#### Scenario: Confirmation link works
- **WHEN** the user opens the link from the email
- **THEN** the email address is confirmed and the user can sign in

### Requirement: Password reset email
When a user requests a password reset for the address of a confirmed account with login method `Password`, the system SHALL send an email with a link to `/account/reset-password` containing a reset token. For accounts whose profile is managed by an external provider (LDAP, OIDC) the system SHALL NOT send an email. The page SHALL show the same message whether or not the address exists or an email was sent. The token validity SHALL be the Identity default (1 day).

#### Scenario: Reset requested
- **WHEN** "anna@example.com" requests a password reset
- **THEN** an email with a reset link is sent to "anna@example.com"

#### Scenario: Unknown address
- **WHEN** "nobody@example.com" requests a password reset
- **THEN** no email is sent and the page shows the same confirmation message

#### Scenario: Externally managed account
- **WHEN** the address of an OIDC account requests a password reset
- **THEN** no email is sent and the page shows the same confirmation message

### Requirement: Invitation email for accounts without password
The system SHALL provide an invitation email for accounts that an administrator creates without a password. The email SHALL ask the user to set a password through a set-password link. The email SHALL contain the user name and SHALL NOT contain a password.

#### Scenario: Account without password
- **WHEN** an administrator creates account "ben" without password and chooses to notify
- **THEN** "ben" receives an invitation with a link to set a password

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
