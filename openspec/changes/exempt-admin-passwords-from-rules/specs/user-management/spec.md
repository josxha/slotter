## MODIFIED Requirements

### Requirement: Account field validation
User name and email SHALL each be unique (case-insensitive) across all accounts and login methods; this SHALL hold for every way an account is created or changed (see local-accounts, ldap-sign-in, oidc-sign-in). The email SHALL be valid. Only accounts whose directory or provider supplies no email MAY have none. A given password SHALL NOT be empty; the password rules of local-accounts SHALL NOT apply to it. The same validation SHALL apply on creation and on change.

#### Scenario: Duplicate email
- **GIVEN** an account with email "ben@example.com"
- **WHEN** an administrator creates "ben2" with email "BEN@example.com"
- **THEN** creation is rejected with an error for the email and no account is created

#### Scenario: Weak password
- **WHEN** an administrator creates "ben" with password "123"
- **THEN** account "ben" exists and "ben" can sign in with that password

### Requirement: Set password by an administrator
For a local account an authorized user SHALL set a new password. It SHALL replace the existing one and SHALL NOT be sent. Any non-empty password SHALL be accepted; the password rules of local-accounts SHALL NOT apply. The action SHALL be recorded without the password.

#### Scenario: Set password
- **WHEN** an administrator sets a new valid password for "ben"
- **THEN** the old password no longer works and the new one does

#### Scenario: Simple password
- **WHEN** an administrator sets the password "123" for "ben"
- **THEN** the old password no longer works and the new one does
