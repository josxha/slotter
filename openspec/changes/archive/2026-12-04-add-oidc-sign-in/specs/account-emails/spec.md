## MODIFIED Requirements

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
