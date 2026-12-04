## MODIFIED Requirements

### Requirement: First account becomes administrator
When a user account is created (local registration or first sign-in through LDAP or OIDC) and no other user account exists, the system SHALL assign `Administrator` to it. Later accounts SHALL get no role.

#### Scenario: First account
- **GIVEN** no user account exists
- **WHEN** "jdoe" signs in through LDAP for the first time
- **THEN** the account "jdoe" is created and holds `Administrator`

#### Scenario: First account through OIDC
- **GIVEN** no user account exists
- **WHEN** "jdoe" signs in through OIDC for the first time
- **THEN** the account "jdoe" is created and holds `Administrator`

#### Scenario: Concurrent first accounts
- **GIVEN** no user account exists
- **WHEN** several accounts are created at the same time
- **THEN** exactly one of them holds `Administrator`

#### Scenario: Second account
- **GIVEN** one user account exists
- **WHEN** "anna" registers a local account
- **THEN** "anna" holds no role

#### Scenario: Existing installation
- **GIVEN** accounts exist and none holds `Administrator`
- **WHEN** a new account is created
- **THEN** the new account holds no role
