## ADDED Requirements

### Requirement: Turn off local sign-in
The setting `Accounts:AllowLocalSignIn` (default `true`) SHALL control sign-in with a password stored in Slotter. With `false`, such passwords SHALL NOT sign anyone in, also not through the fallback to local accounts (see ldap-sign-in). Registration SHALL be off as with `Accounts:AllowRegistration` set to `false`. `/account/forgot-password` and `/account/reset-password` SHALL show the sign-in page and SHALL NOT send an email or change a password.

#### Scenario: Local password rejected
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **AND** the local account "ben" with email "ben@example.org"
- **WHEN** the user enters "ben@example.org" and the correct password
- **THEN** "ben" is not signed in

#### Scenario: No fallback to local accounts
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **AND** a local account "admin" that is not in the directory and the fallback is on
- **WHEN** "admin" signs in with the local password
- **THEN** "admin" is not signed in

#### Scenario: Registration off with local sign-in
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **WHEN** a visitor registers "anna@example.org" with a valid password
- **THEN** no account "anna@example.org" exists and no email is sent

#### Scenario: Password reset off
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **AND** the local account "ben" with email "ben@example.org"
- **WHEN** someone requests a password reset for "ben@example.org"
- **THEN** no email is sent

### Requirement: Local sessions end
While local sign-in is off, accounts with a password stored in Slotter that are still signed in from before SHALL be signed out at their next request, also on pages that are already open.

#### Scenario: Session from before the switch
- **GIVEN** "ben" signed in with a local password
- **AND** local sign-in was turned off afterwards
- **WHEN** "ben" opens `/account/manage`
- **THEN** the sign-in page is shown

### Requirement: Sign-in page without local sign-in
While local sign-in is off, `/account/login` SHALL NOT link to password reset, registration or resending the confirmation email. It SHALL show the user name and password form only while LDAP sign-in is enabled, and the OIDC provider's button while OIDC is enabled.

#### Scenario: Only the directory form
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **AND** `Ldap:Enabled` is true
- **WHEN** a visitor who is not signed in opens `/account/login`
- **THEN** the page shows the user name and password form but no link to password reset, registration or resending the confirmation email

### Requirement: No sign-in method left
The system SHALL refuse to start when `Accounts:AllowLocalSignIn` is `false` and neither OIDC nor LDAP sign-in is enabled, with a message naming the setting.

#### Scenario: Nobody could sign in
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **WHEN** `Oidc:Enabled` and `Ldap:Enabled` are false
- **THEN** startup fails with a configuration error naming the setting
