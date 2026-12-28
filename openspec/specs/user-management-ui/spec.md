# user-management-ui Specification

## Purpose

Pages to list, create, edit and delete user accounts, in English and German.

## Requirements

### Requirement: User list
Users with "Manage users" SHALL see page `/users` listing accounts sorted by user name with user name, full name, email, login method, status, roles and last activity (date, or "never"), 50 per page, and a search over user name, email and full name (case-insensitive, as the role member search). The page SHALL require the permission; others get the access denied page.

#### Scenario: Search
- **GIVEN** accounts "jdoe" (Jane Doe) and "ben"
- **WHEN** the user searches "jane"
- **THEN** only "jdoe" is listed

#### Scenario: No permission
- **GIVEN** a user who holds every permission but not "Manage users"
- **WHEN** the user opens `/users`
- **THEN** the access denied page is shown

### Requirement: Create form
The page SHALL offer "New user" with fields user name, email, first name, last name, one field per defined attribute, a role selection (only with "Manage role members"; roles with permissions the user does not hold cannot be selected), and a choice "Send invitation" (default) or "Set password"; "Set password" shows the password field. A hint SHALL state that the invitation asks the user to set a password.

#### Scenario: Create with invitation
- **WHEN** the user fills user name and email, keeps "Send invitation" and saves
- **THEN** the account is created and the message states that the invitation was sent

### Requirement: Create form feedback
Errors SHALL be shown at the fields and nothing SHALL be saved while errors exist. After saving, a message SHALL state whether the email was sent.

#### Scenario: Email failed
- **GIVEN** sending fails
- **WHEN** the user saves a new account
- **THEN** a warning states that the account was created but the email was not sent

### Requirement: Edit form
Opening an account SHALL show the same fields filled in, without password field. For non-local accounts the profile fields SHALL be read-only with a hint naming the login method. For accounts holding permissions the user does not hold, user name and email SHALL be read-only and password, deactivate and delete actions SHALL be hidden with a hint.

#### Scenario: LDAP account read-only
- **WHEN** the user opens LDAP account "jdoe"
- **THEN** the profile fields are disabled and the hint states that the profile comes from LDAP

### Requirement: Password actions in the form
For local accounts the edit form SHALL offer "Send set-password email" and "Set password". "Set password" SHALL open a dialog with a password field; the dialog SHALL state that the password is not sent to the user.

#### Scenario: Send set-password email
- **WHEN** the user clicks "Send set-password email" for "ben"
- **THEN** a success message names "ben@example.com"

### Requirement: Deactivate in the UI
The list SHALL show a status "deactivated" and SHALL filter by status (all, active, deactivated). The edit form SHALL offer "Deactivate" or "Reactivate"; deactivating SHALL require confirming a dialog stating that the user is signed out. The own account SHALL offer no deactivate action.

#### Scenario: Deactivate from the form
- **WHEN** the user deactivates "ben" and confirms
- **THEN** "ben" is shown as deactivated in the list

### Requirement: Delete dialog
Deleting an account SHALL require confirming a dialog that names the account, states that deletion cannot be undone and shows the wallet balance if it is above 0 ("The wallet balance of <amount> will be lost") and offers the choice "Keep bookings and registrations anonymized" (default) or "Delete bookings and registrations". The own account SHALL offer no delete action.

#### Scenario: Confirmed deletion
- **WHEN** the user deletes "ben", keeps the default and confirms
- **THEN** "ben" disappears from the list and a success message is shown

#### Scenario: Cancelled deletion
- **WHEN** the user cancels the dialog
- **THEN** "ben" still exists

#### Scenario: Account with wallet balance
- **GIVEN** the wallet of "ben" has balance 15.00
- **WHEN** the user deletes "ben"
- **THEN** the dialog says that the wallet balance of 15.00 will be lost

### Requirement: Navigation entry
Under the heading "Users and roles", the navigation SHALL show an entry "Users" shown only to users with "Manage users".

#### Scenario: Entry visible
- **GIVEN** a user who holds only "Manage users"
- **WHEN** the user opens `/`
- **THEN** the "Users" entry is shown

### Requirement: Localized user pages
All texts of the user pages, including login method names, hints, dialogs and messages, SHALL be available in English and German following the active UI culture.

#### Scenario: German UI
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/users`
- **THEN** all labels are German

### Requirement: Sort the user list
The user list SHALL be sortable by user name, full name, email or last activity, ascending or descending, across all pages. Accounts without the value SHALL come last in both directions; ties SHALL be ordered by user name.

#### Scenario: Sort by last activity
- **GIVEN** "zoe" was last active on 2027-01-01, "admin" on 2027-02-01 and "bob" never
- **WHEN** an administrator sorts by last activity ascending
- **THEN** the order is "zoe", "admin", "bob"

### Requirement: User pages while local sign-in is off
While `Accounts:AllowLocalSignIn` is `false` (see local-accounts), `/users` SHALL NOT offer "New user", and the edit form of a local account SHALL offer neither "Send set-password email" nor "Set password".

#### Scenario: No new user
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **WHEN** an authorized user opens `/users`
- **THEN** the page offers no "New user"
