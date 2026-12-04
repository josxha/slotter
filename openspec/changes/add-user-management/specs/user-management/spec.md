# Spec Delta

## Purpose

Rules for creating, changing and deleting user accounts by users with the permission "manage users".

## ADDED Requirements

### Requirement: Permission to manage users
The permission catalog SHALL contain "Manage users". Every operation in this capability SHALL require it and SHALL be rejected otherwise.

#### Scenario: Missing permission
- **GIVEN** a user without "manage users"
- **WHEN** the user calls any user management operation
- **THEN** the operation is rejected and nothing changes

### Requirement: Create a local account
An authorized user SHALL create an account with login method "password" from: user name (required), email (required), first name, last name, office, title, phone, password (optional) and roles. User name and email SHALL be unique (case-insensitive) and the email SHALL be valid. A given password SHALL satisfy the Identity password rules. The email address SHALL be marked as confirmed. The account SHALL be created with the rules of `access-control` (first account becomes administrator) and recorded as "account created".

#### Scenario: Create with password
- **WHEN** an administrator creates "ben" with email "ben@example.com" and a valid password
- **THEN** account "ben" exists, its email is confirmed and "ben" can sign in with that password

#### Scenario: Duplicate email
- **GIVEN** an account with email "ben@example.com"
- **WHEN** an administrator creates "ben2" with email "BEN@example.com"
- **THEN** creation is rejected with an error for the email and no account is created

#### Scenario: Weak password
- **WHEN** an administrator creates "ben" with password "123"
- **THEN** creation is rejected with the password rule errors

### Requirement: Invitation on creation
An account created without password SHALL have no password and the system SHALL send the invitation email with a link to set a password. For an account created with password, sending the invitation email without link SHALL be optional; the default SHALL be to send it. No email SHALL contain a password. If sending fails, the account SHALL remain and the caller SHALL be told that the email was not sent.

#### Scenario: Created without password
- **WHEN** an administrator creates "ben" without password
- **THEN** "ben" has no password
- **AND** "ben@example.com" receives an invitation with a link to `/account/reset-password`

#### Scenario: Set password from invitation
- **GIVEN** "ben" was created without password
- **WHEN** "ben" opens the invitation link and enters a valid password
- **THEN** "ben" can sign in with that password

#### Scenario: Created with password, notification off
- **WHEN** an administrator creates "ben" with password and turns the notification off
- **THEN** no email is sent

#### Scenario: Sending fails
- **GIVEN** the SMTP server is unreachable
- **WHEN** an administrator creates "ben" without password
- **THEN** account "ben" exists and the result states that the invitation was not sent

### Requirement: Change an account
An authorized user SHALL change user name, email, first name, last name, office, title and phone of a local account with the same validation as on creation. For accounts with another login method (LDAP, external providers) these fields SHALL NOT be changeable, because sign-in overwrites them. Changing the email SHALL keep it confirmed. The change SHALL be recorded as "account changed" with the changed field names.

#### Scenario: Change name
- **WHEN** an administrator changes the last name of "ben" to "Miller"
- **THEN** the account has last name "Miller" and an "account changed" event lists "LastName"

#### Scenario: LDAP account
- **GIVEN** "jdoe" has login method LDAP
- **WHEN** an authorized user tries to change the email of "jdoe"
- **THEN** the change is rejected

### Requirement: Password actions
For local accounts an authorized user SHALL either send a set-password email or set a new password. The set-password email SHALL use the invitation template with a link to set a password; the account and its current password SHALL stay unchanged until the user uses the link. Setting a password SHALL replace the existing one, SHALL satisfy the password rules and SHALL NOT send the password. Both actions SHALL be recorded without the password or token. Accounts with another login method SHALL offer neither action.

#### Scenario: Send set-password email
- **WHEN** an administrator sends a set-password email to "ben"
- **THEN** "ben@example.com" receives the invitation with a set-password link and "ben" can still sign in with the old password

#### Scenario: Set password
- **WHEN** an administrator sets a new valid password for "ben"
- **THEN** the old password no longer works and the new one does

### Requirement: Protected accounts
A user SHALL NOT delete the own account through user management. Only members of `Administrator` SHALL change, set a password for, send a set-password email to, or delete a member of `Administrator`. Deleting the last member of `Administrator` SHALL be rejected (`access-control`).

#### Scenario: Delete own account
- **WHEN** an administrator tries to delete the own account
- **THEN** the deletion is rejected

#### Scenario: Non-administrator and administrator account
- **GIVEN** "hiwi" holds "manage users" but not `Administrator`
- **WHEN** "hiwi" tries to set the password of an administrator
- **THEN** the action is rejected

### Requirement: Role assignment on accounts
When creating or changing an account, roles SHALL be assignable only by a user who also holds "manage roles". `Administrator` SHALL be assignable or removable only by members of `Administrator`. Role changes SHALL follow and be recorded by the rules of `access-control`.

#### Scenario: Without manage roles
- **GIVEN** "hiwi" holds "manage users" but not "manage roles"
- **WHEN** "hiwi" creates an account with role "Student assistant"
- **THEN** the role assignment is rejected

### Requirement: Delete an account
An authorized user SHALL delete an account permanently. The caller SHALL choose whether data owned by the user (bookings and later data) is deleted or kept. Deletion SHALL call every registered deletion participant with this choice inside the deletion; if a participant fails, nothing SHALL be deleted. Role memberships, logins and tokens SHALL always be deleted. Event log entries SHALL be kept (snapshots). The deletion SHALL be recorded as "account deleted" with the chosen option.

#### Scenario: Delete and keep data
- **WHEN** an administrator deletes "ben" and chooses to keep owned data
- **THEN** account "ben" no longer exists and each participant was called with "keep"

#### Scenario: Participant fails
- **GIVEN** a deletion participant throws
- **WHEN** an administrator deletes "ben"
- **THEN** account "ben" still exists and the error is reported

### Requirement: Account events
The system SHALL record in the event log: account created by an administrator (actor, login method, whether an invitation was sent), account changed (changed fields), password set by an administrator, set-password email sent, account deleted (owned data deleted or kept). No password or token SHALL be recorded.

#### Scenario: Created event
- **WHEN** an administrator creates "ben" without password
- **THEN** an event "account created" with the administrator as actor, "ben" as subject and "invitation sent" is recorded
