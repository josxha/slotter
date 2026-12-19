## MODIFIED Requirements

### Requirement: Change email and password
Local accounts SHALL change the email at `/account/manage/email`; an address used by another account as user name or email SHALL be rejected; the new address SHALL take effect only after its confirmation link is opened (see account-emails). Local accounts SHALL change the password at `/account/manage/change-password` with the current password. Accounts managed by a directory or provider follow oidc-sign-in, "Provider-managed profile fields".

#### Scenario: Change email
- **WHEN** "ben" enters "ben.new@example.org" on the email page
- **THEN** a confirmation link is sent to "ben.new@example.org" and the email stays "ben@example.org" until it is opened

#### Scenario: Address used as a user name
- **GIVEN** the local account "ben" with email "ben@example.org" and an account with user name "carl@example.org"
- **WHEN** "ben" opens the confirmation link for "carl@example.org"
- **THEN** the page says the address is in use and the email of "ben" stays "ben@example.org"

#### Scenario: Change password
- **WHEN** "ben" enters the current and a new valid password
- **THEN** the new password works and the old one does not

## ADDED Requirements

### Requirement: User name on email change
Confirming a new email SHALL NOT change the user name, except that a user name equal to the old email (case-insensitive) SHALL become the new email.

#### Scenario: User name stays
- **GIVEN** the local account "ben" with email "ben@example.org"
- **WHEN** "ben" opens the confirmation link for "ben.new@example.org"
- **THEN** the email of "ben" is "ben.new@example.org" and the user name is still "ben"

#### Scenario: User name follows the email
- **GIVEN** the local account "anna@example.org" with email "anna@example.org"
- **WHEN** "anna@example.org" opens the confirmation link for "anna.new@example.org"
- **THEN** user name and email of the account are "anna.new@example.org"
