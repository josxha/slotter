## MODIFIED Requirements

### Requirement: Permission to manage users
The permission catalog SHALL contain "Manage users". Every operation in this capability SHALL require it and SHALL be rejected otherwise.

#### Scenario: Missing permission
- **GIVEN** a user without "Manage users"
- **WHEN** the user calls any user management operation
- **THEN** the operation is rejected and nothing changes

### Requirement: Account field validation
User name and email SHALL each be unique (case-insensitive) across all accounts and login methods; this SHALL hold for every way an account is created or changed (see local-accounts, ldap-sign-in, oidc-sign-in). The email SHALL be valid. Only accounts whose directory or provider supplies no email MAY have none. A given password SHALL satisfy the password rules (see local-accounts, "Password rules"). The same validation SHALL apply on creation and on change.

#### Scenario: Duplicate email
- **GIVEN** an account with email "ben@example.com"
- **WHEN** an administrator creates "ben2" with email "BEN@example.com"
- **THEN** creation is rejected with an error for the email and no account is created

#### Scenario: Weak password
- **WHEN** an administrator creates "ben" with password "123"
- **THEN** creation is rejected with the password rule errors

### Requirement: Change an account
An authorized user SHALL change user name, email, first name, last name and attribute values of a local account. Changing the email SHALL keep it confirmed. Changing user name or email of another account SHALL invalidate existing password reset links. The change SHALL be recorded as "account changed" with the changed field names.

#### Scenario: Change name
- **WHEN** an administrator changes the last name of "ben" to "Miller"
- **THEN** the account has last name "Miller" and an "account changed" event lists the last name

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
The user form SHALL allow assigning and removing roles only to users who hold "Manage roles". Only roles whose permissions the acting user holds SHALL be assignable or removable (`access-control`). Role changes SHALL be recorded by the rules of `access-control`.

#### Scenario: Assign role on creation
- **GIVEN** an administrator
- **WHEN** the administrator creates "ben" with role "Student assistant"
- **THEN** "ben" holds "Student assistant" and a "member added" event is recorded

#### Scenario: Without manage roles
- **GIVEN** "hiwi" holds "Manage users" but not "Manage roles"
- **WHEN** "hiwi" creates an account with role "Student assistant"
- **THEN** the role assignment is rejected

### Requirement: Delete an account
An authorized user SHALL delete an account permanently. The caller SHALL choose whether data owned by the user is deleted or kept anonymized. Owned data SHALL be deleted or anonymized together with the account; if any part fails, nothing SHALL be deleted. Role memberships, external sign-in links and tokens SHALL always be deleted. Event log entries SHALL be kept (see event-log). The deletion SHALL be recorded as "account deleted" with the chosen option.

#### Scenario: Delete and keep data
- **WHEN** an administrator deletes "ben" and chooses to keep owned data
- **THEN** account "ben" no longer exists and his past bookings and registrations remain anonymized

#### Scenario: Participant fails
- **GIVEN** the data of "ben" cannot be deleted because of an error
- **WHEN** an administrator deletes "ben"
- **THEN** account "ben" still exists and the error is reported

### Requirement: Delete the own account
Users deleting their own account under personal data SHALL get the same deletion as by an administrator, with owned data kept anonymized.

#### Scenario: Own account deleted
- **GIVEN** "ben" has a past booking
- **WHEN** "ben" deletes the own account under personal data
- **THEN** account "ben" no longer exists and the booking shows "deleted user"

