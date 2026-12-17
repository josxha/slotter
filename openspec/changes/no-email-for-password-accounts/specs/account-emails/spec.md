## REMOVED Requirements

### Requirement: Invitation email
**Reason**: It described an email for accounts created with a password, which `user-management` rules out. Replaced by "Invitation email for accounts without password".
**Migration**: None; the app sends no email for accounts created with a password.

## ADDED Requirements

### Requirement: Invitation email for accounts without password
The system SHALL provide an invitation email for accounts that an administrator creates without a password. The email SHALL ask the user to set a password through a set-password link. The email SHALL contain the user name and SHALL NOT contain a password. Accounts created with a password get no email (`user-management`).

#### Scenario: Account without password
- **WHEN** an administrator creates account "ben" without password and chooses to notify
- **THEN** "ben" receives an invitation with a link to set a password
