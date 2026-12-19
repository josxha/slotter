## ADDED Requirements

### Requirement: User pages while local sign-in is off
While `Accounts:AllowLocalSignIn` is `false` (see local-accounts), `/users` SHALL NOT offer "New user", and the edit form of a local account SHALL offer neither "Send set-password email" nor "Set password".

#### Scenario: No new user
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **WHEN** an authorized user opens `/users`
- **THEN** the page offers no "New user"
