## MODIFIED Requirements

### Requirement: Secrets in backups
Password hashes, external sign-in links and calendar subscription links SHALL be part of the users section unless the backup is created with "without passwords and sign-in links". Restoring users from such a backup SHALL keep the passwords, sign-in links and subscription links of existing accounts and create new accounts without them. Configuration values (connection strings, email, LDAP and OpenID Connect settings) SHALL never be part of a backup.

#### Scenario: Backup without passwords
- **GIVEN** a backup of users created without passwords and sign-in links
- **WHEN** it is restored into an instance without "jdoe"
- **THEN** "jdoe" exists and cannot sign in with a password until one is set

#### Scenario: Subscription link left out
- **GIVEN** "jdoe" has a subscription link
- **AND** a backup of users created without passwords and sign-in links
- **WHEN** it is restored into an instance without "jdoe"
- **THEN** "jdoe" exists and has no subscription link
