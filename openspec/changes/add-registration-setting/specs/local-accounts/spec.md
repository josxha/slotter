## ADDED Requirements

### Requirement: Turn off self-registration
The setting `Accounts:AllowRegistration` (default `true`) SHALL control self-registration. With `false`, `/account/register` and `/account/resend-email-confirmation` SHALL show the sign-in page instead, also for direct requests, and SHALL NOT create an account or send an email. Accounts created by administrators (see user-management) or on first OIDC sign-in (see oidc-sign-in) and sign-in with existing local accounts SHALL NOT be affected.

#### Scenario: Registration turned off
- **GIVEN** the setting `Accounts:AllowRegistration` is `false`
- **WHEN** a visitor who is not signed in opens `/account/register`
- **THEN** the sign-in page is shown

#### Scenario: Register while turned off
- **GIVEN** the setting `Accounts:AllowRegistration` is `false`
- **WHEN** a visitor registers "anna@example.org" with a valid password
- **THEN** no account "anna@example.org" exists and no email is sent

#### Scenario: No registration links
- **GIVEN** the setting `Accounts:AllowRegistration` is `false`
- **WHEN** a visitor who is not signed in opens `/account/login`
- **THEN** the page links to password reset but not to registration or resending the confirmation email

#### Scenario: Local sign-in still works
- **GIVEN** the setting `Accounts:AllowRegistration` is `false`
- **AND** the local account "ben" with email "ben@example.org"
- **WHEN** the user enters "ben@example.org" and the correct password
- **THEN** "ben" is signed in

## MODIFIED Requirements

### Requirement: Sign in with a local password
The sign-in page `/account/login` SHALL accept the user name or the email and the password. "Remember me" SHALL keep the user signed in across browser restarts until 14 days without a request pass; without it the session ends with the browser. Unknown names, wrong passwords and unconfirmed addresses SHALL get one invalid sign-in message. Wrong passwords SHALL NOT lock the account. The page SHALL link to password reset and, if registration is allowed, to registration and resending confirmation.

#### Scenario: Sign in with email
- **GIVEN** the local account "ben" with email "ben@example.org"
- **WHEN** the user enters "ben@example.org" and the correct password
- **THEN** "ben" is signed in

#### Scenario: Unknown user
- **WHEN** someone signs in as "nobody"
- **THEN** the invalid sign-in message is shown and a "sign-in failed" event with the entered name is recorded
