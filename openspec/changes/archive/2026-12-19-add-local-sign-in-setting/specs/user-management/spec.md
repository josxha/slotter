## ADDED Requirements

### Requirement: No password accounts while local sign-in is off
While `Accounts:AllowLocalSignIn` is `false` (see local-accounts), creating an account with login method "password", sending a set-password email and setting a password SHALL be rejected, because these accounts cannot sign in. Existing local accounts SHALL remain and can be changed, deactivated and deleted.

#### Scenario: Create rejected
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **WHEN** an administrator creates "ben" with email "ben@example.com" and a valid password
- **THEN** no account "ben" exists

#### Scenario: Existing local account deleted
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **AND** the local account "ben" with email "ben@example.org"
- **WHEN** an administrator deletes "ben" and chooses to keep owned data
- **THEN** account "ben" no longer exists and his past bookings and registrations remain anonymized
