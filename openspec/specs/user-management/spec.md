# user-management Specification

## Purpose

Rules for creating, changing and deleting user accounts by users with the permission "Manage users".

## Requirements

### Requirement: Permission to manage users
The permission catalog SHALL contain "Manage users". Every operation in this capability SHALL require it and SHALL be rejected otherwise.

#### Scenario: Missing permission
- **GIVEN** a user without "Manage users"
- **WHEN** the user calls any user management operation
- **THEN** the operation is rejected and nothing changes

### Requirement: Create a local account
An authorized user SHALL create an account with login method "password" from: user name (required), email (required), first name, last name, attribute values (`user-attributes`), password or invitation, and roles. The email address SHALL be marked as confirmed. The account SHALL be created with the rules of `access-control` (first account becomes administrator) and recorded as "account created".

#### Scenario: Create with password
- **WHEN** an administrator creates "ben" with email "ben@example.com" and a valid password
- **THEN** account "ben" exists, its email is confirmed and "ben" can sign in with that password

### Requirement: Account field validation
User name and email SHALL each be unique (case-insensitive) across all accounts and login methods; this SHALL hold for every way an account is created or changed (see local-accounts, ldap-sign-in, oidc-sign-in). The email SHALL be valid. Only accounts whose directory or provider supplies no email MAY have none. A given password SHALL satisfy the password rules (see local-accounts, "Password rules"). The same validation SHALL apply on creation and on change.

#### Scenario: Duplicate email
- **GIVEN** an account with email "ben@example.com"
- **WHEN** an administrator creates "ben2" with email "BEN@example.com"
- **THEN** creation is rejected with an error for the email and no account is created

#### Scenario: Weak password
- **WHEN** an administrator creates "ben" with password "123"
- **THEN** creation is rejected with the password rule errors

### Requirement: Password or invitation on creation
The caller SHALL choose exactly one of: set a password, or send an invitation. With a password, no email SHALL be sent. With an invitation, the account SHALL have no password and the system SHALL send the invitation email with a link to set a password. No email SHALL contain a password. If sending fails, the account SHALL remain and the caller SHALL be told that the email was not sent.

#### Scenario: Created with invitation
- **WHEN** an administrator creates "ben" with invitation
- **THEN** "ben" has no password
- **AND** "ben@example.com" receives an invitation with a link to `/account/reset-password`

#### Scenario: Created with password
- **WHEN** an administrator creates "ben" with a password
- **THEN** no email is sent

#### Scenario: Set password from invitation
- **GIVEN** "ben" was created with invitation
- **WHEN** "ben" opens the invitation link and enters a valid password
- **THEN** "ben" can sign in with that password

#### Scenario: Sending fails
- **GIVEN** the SMTP server is unreachable
- **WHEN** an administrator creates "ben" with invitation
- **THEN** account "ben" exists and the result states that the invitation was not sent

### Requirement: Change an account
An authorized user SHALL change user name, email, first name, last name and attribute values of a local account. Changing the email SHALL keep it confirmed. Changing user name or email of another account SHALL invalidate existing password reset links. The change SHALL be recorded as "account changed" with the changed field names.

#### Scenario: Change name
- **WHEN** an administrator changes the last name of "ben" to "Miller"
- **THEN** the account has last name "Miller" and an "account changed" event lists the last name

### Requirement: Externally managed profile
For accounts with another login method (LDAP, external providers) the profile fields SHALL NOT be changeable, because sign-in overwrites them. Password actions SHALL NOT be offered for them.

#### Scenario: LDAP account
- **GIVEN** "jdoe" has login method LDAP
- **WHEN** an authorized user tries to change the email of "jdoe"
- **THEN** the change is rejected

### Requirement: Send set-password email
For a local account an authorized user SHALL send a set-password email. It SHALL use the invitation template with a link to set a password. The account and its current password SHALL stay unchanged until the user uses the link. The action SHALL be recorded without the token.

#### Scenario: Send set-password email
- **WHEN** an administrator sends a set-password email to "ben"
- **THEN** "ben@example.com" receives the invitation with a set-password link and "ben" can still sign in with the old password

### Requirement: Set password by an administrator
For a local account an authorized user SHALL set a new password. It SHALL replace the existing one, SHALL satisfy the password rules and SHALL NOT be sent. The action SHALL be recorded without the password.

#### Scenario: Set password
- **WHEN** an administrator sets a new valid password for "ben"
- **THEN** the old password no longer works and the new one does

### Requirement: Scope of the permission
"Manage users" SHALL allow changing the profile of every account, including the own account. A user SHALL NOT delete or deactivate the own account through user management; deleting the own account from the profile follows "Delete the own account". The last active member of `Administrator` is protected by `access-control`.

#### Scenario: Edit own account
- **WHEN** a user with "Manage users" changes the own last name
- **THEN** the change is saved

#### Scenario: Delete own account
- **WHEN** an administrator tries to delete the own account
- **THEN** the deletion is rejected

### Requirement: Account actions need the target's permissions
Changing user name or email of another account, setting a password, sending a set-password email, deactivating, reactivating and deleting SHALL require that the acting user holds every permission the target account holds; otherwise they SHALL be rejected. A changed email allows a password reset and thus a takeover. Accounts of members of `Administrator` SHALL be managed this way only by members of `Administrator`.

#### Scenario: Account with more permissions
- **GIVEN** "hiwi" holds "Manage users" but not `Administrator`
- **WHEN** "hiwi" tries to set the password of an administrator
- **THEN** the action is rejected
- **AND** "hiwi" can still change the administrator's last name

#### Scenario: Email of an administrator
- **GIVEN** "hiwi" holds "Manage users" but not `Administrator`
- **WHEN** "hiwi" changes the email of an administrator
- **THEN** the change is rejected and the email stays unchanged

#### Scenario: Full permissions without Administrator
- **GIVEN** "staff" holds every permission through a custom role but is not a member of `Administrator`
- **WHEN** "staff" sets the password of an administrator
- **THEN** the action is rejected

### Requirement: Role assignment on accounts
The user form SHALL allow assigning and removing roles only to users who hold "Manage role members". Only roles whose permissions the acting user holds SHALL be assignable or removable (`access-control`). `Signed-in users` SHALL NOT be assignable or removable. Role changes SHALL be recorded by the rules of `access-control`.

#### Scenario: Assign role on creation
- **GIVEN** an administrator
- **WHEN** the administrator creates "ben" with role "Student assistant"
- **THEN** "ben" holds "Student assistant" and a "member added" event is recorded

#### Scenario: Without manage roles
- **GIVEN** "hiwi" holds "Manage users" but not "Manage role members"
- **WHEN** "hiwi" creates an account with role "Student assistant"
- **THEN** the role assignment is rejected

#### Scenario: Role for signed-in users not assignable
- **GIVEN** an administrator
- **WHEN** the administrator creates "ben" with role `Signed-in users`
- **THEN** the role assignment is rejected

### Requirement: Deactivate an account
An authorized user SHALL deactivate and reactivate any account. A deactivated user SHALL NOT sign in with any method; the sign-in page SHALL state that the account is deactivated. Sessions of a deactivated user SHALL end within one minute: the next request or interactive revalidation signs the user out. Deactivation SHALL keep all data. Both actions SHALL be recorded.

#### Scenario: Sign-in of deactivated user
- **GIVEN** "ben" is deactivated
- **WHEN** "ben" signs in with the correct password
- **THEN** sign-in fails with the message that the account is deactivated

#### Scenario: Wrong password of deactivated user
- **GIVEN** "ben" is deactivated
- **WHEN** someone signs in as "ben" with a wrong password
- **THEN** sign-in fails with the generic invalid sign-in message

#### Scenario: Active session ends
- **GIVEN** "ben" is signed in
- **WHEN** an administrator deactivates "ben"
- **THEN** within one minute "ben" is signed out and sees the sign-in page

#### Scenario: Reactivate
- **WHEN** an administrator reactivates "ben"
- **THEN** "ben" can sign in again

### Requirement: Delete an account
An authorized user SHALL delete an account permanently. The caller SHALL choose whether data owned by the user is deleted or kept anonymized. Owned data SHALL be deleted or anonymized together with the account; if any part fails, nothing SHALL be deleted. Role memberships, external sign-in links and tokens SHALL always be deleted. Event log entries SHALL be kept (see event-log). The deletion SHALL be recorded as "account deleted" with the chosen option.

#### Scenario: Delete and keep data
- **WHEN** an administrator deletes "ben" and chooses to keep owned data
- **THEN** account "ben" no longer exists and his past bookings and registrations remain anonymized

#### Scenario: Participant fails
- **GIVEN** the data of "ben" cannot be deleted because of an error
- **WHEN** an administrator deletes "ben"
- **THEN** account "ben" still exists and the error is reported

### Requirement: Account events
The system SHALL record in the event log: account created by an administrator (actor, login method, whether an invitation was sent), account changed (changed fields), password set by an administrator, set-password email sent, account deactivated, account reactivated, account deleted (owned data deleted or kept). No password or token SHALL be recorded.

#### Scenario: Created event
- **WHEN** an administrator creates "ben" with invitation
- **THEN** an event "account created" with the administrator as actor, "ben" as subject and "invitation sent" is recorded

### Requirement: Delete the own account
Users deleting their own account under personal data SHALL get the same deletion as by an administrator, with owned data kept anonymized.

#### Scenario: Own account deleted
- **GIVEN** "ben" has a past booking
- **WHEN** "ben" deletes the own account under personal data
- **THEN** account "ben" no longer exists and the booking shows "deleted user"

### Requirement: Account activity
Each account SHALL store its creation time and the time of its last activity. Last activity SHALL be set on each successful sign-in with any method and on authenticated requests, at most once per day per account. Requests in a view as a user (`view-as`) SHALL set the last activity of the viewer, not of the viewed user.

#### Scenario: Sign-in sets activity
- **WHEN** "jdoe" signs in
- **THEN** the last activity of "jdoe" is the sign-in time

#### Scenario: Remembered session
- **GIVEN** "jdoe" last signed in 20 days ago and stays signed in through "remember me"
- **WHEN** "jdoe" opens a page today
- **THEN** the last activity of "jdoe" is today

#### Scenario: View as user
- **GIVEN** "anna" was last active 10 days ago
- **WHEN** an administrator views Slotter as "anna" and opens `/bookings`
- **THEN** the last activity of "anna" is 10 days ago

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

### Requirement: Legal documents when accepting an invitation
Setting the first password through an invitation link SHALL require the checkboxes of registration (`local-accounts`) for the configured legal documents. Without them, the password SHALL NOT be set and the missing checkbox SHALL show an error. On success, both times SHALL be stored. Resetting an existing password SHALL NOT ask.

#### Scenario: Invitation without accepting
- **GIVEN** terms of use are configured
- **AND** "ben" was created with invitation
- **WHEN** "ben" opens the invitation link and enters a valid password without accepting the terms of use
- **THEN** "ben" has no password and the checkbox shows an error

#### Scenario: Invitation with accepted terms
- **GIVEN** terms of use are configured
- **AND** "ben" was created with invitation
- **WHEN** "ben" opens the invitation link, enters a valid password and accepts the terms of use
- **THEN** "ben" can sign in with that password and the time of acceptance is stored

#### Scenario: Password reset is not asked
- **GIVEN** terms of use are configured
- **WHEN** an administrator sends a set-password email to "ben"
- **THEN** the set-password page shows no terms of use checkbox
