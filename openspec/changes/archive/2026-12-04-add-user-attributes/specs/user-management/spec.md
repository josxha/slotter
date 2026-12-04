# Spec Delta

## MODIFIED Requirements

### Requirement: Create a local account
An authorized user SHALL create an account with login method "password" from: user name (required), email (required), first name, last name, attribute values (`user-attributes`), password or invitation, and roles. The email address SHALL be marked as confirmed. The account SHALL be created with the rules of `access-control` (first account becomes administrator) and recorded as "account created".

#### Scenario: Create with password
- **WHEN** an administrator creates "ben" with email "ben@example.com" and a valid password
- **THEN** account "ben" exists, its email is confirmed and "ben" can sign in with that password

### Requirement: Change an account
An authorized user SHALL change user name, email, first name, last name and attribute values of a local account. Changing the email SHALL keep it confirmed. Changing user name or email of another account SHALL invalidate existing password reset links. The change SHALL be recorded as "account changed" with the changed field names.

#### Scenario: Change name
- **WHEN** an administrator changes the last name of "ben" to "Miller"
- **THEN** the account has last name "Miller" and an "account changed" event lists "LastName"
