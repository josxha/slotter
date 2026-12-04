# Spec Delta

## Purpose

Pages to list, create, edit and delete user accounts, in English and German.

## ADDED Requirements

### Requirement: User list
Users with "manage users" SHALL see page `/users` listing accounts sorted by user name with user name, full name, email, login method and roles, 50 per page, and a search over user name, email and full name (case-insensitive, as the role member search). The page SHALL require the permission; others get the access denied page.

#### Scenario: Search
- **GIVEN** accounts "jdoe" (Jane Doe) and "ben"
- **WHEN** the user searches "jane"
- **THEN** only "jdoe" is listed

#### Scenario: No permission
- **WHEN** a user without "manage users" opens `/users`
- **THEN** the access denied page is shown

### Requirement: Create form
The page SHALL offer "New user" with fields user name, email, first name, last name, office, title, phone, password and, if the user holds "manage roles", role checkboxes. With empty password a hint SHALL state that an invitation to set a password is sent. With a password a checkbox "Notify user by email" (checked) SHALL be shown. Errors SHALL be shown at the fields and nothing SHALL be saved while errors exist. After saving, a message SHALL state whether the email was sent.

#### Scenario: Create without password
- **WHEN** the user fills user name and email, leaves the password empty and saves
- **THEN** the account is created and the message states that the invitation was sent

#### Scenario: Email failed
- **GIVEN** sending fails
- **WHEN** the user saves a new account
- **THEN** a warning states that the account was created but the email was not sent

### Requirement: Edit form
Opening an account SHALL show the same fields filled in, without password field. For non-local accounts the profile fields SHALL be read-only with a hint naming the login method. Members of `Administrator` SHALL be read-only with a hint for users who are not administrators themselves.

#### Scenario: LDAP account read-only
- **WHEN** the user opens LDAP account "jdoe"
- **THEN** the profile fields are disabled and the hint states that the profile comes from LDAP

### Requirement: Password actions in the form
For local accounts the edit form SHALL offer "Send set-password email" and "Set password". "Set password" SHALL open a dialog with a password field; the dialog SHALL state that the password is not sent to the user.

#### Scenario: Send set-password email
- **WHEN** the user clicks "Send set-password email" for "ben"
- **THEN** a success message names "ben@example.com"

### Requirement: Delete dialog
Deleting an account SHALL require confirming a dialog that names the account, states that deletion cannot be undone and offers the choice "Keep the user's bookings" (default) or "Delete the user's bookings". The own account SHALL offer no delete action.

#### Scenario: Confirmed deletion
- **WHEN** the user deletes "ben", keeps the default and confirms
- **THEN** "ben" disappears from the list and a success message is shown

#### Scenario: Cancelled deletion
- **WHEN** the user cancels the dialog
- **THEN** "ben" still exists

### Requirement: Navigation entry
The "Administration" group SHALL contain an entry "Users" shown only to users with "manage users".

#### Scenario: Entry visible
- **GIVEN** a user whose role has "manage users"
- **WHEN** the user opens the "Administration" group
- **THEN** the "Users" entry is shown

### Requirement: Localized user pages
All texts of the user pages, including login method names, hints, dialogs and messages, SHALL be available in English and German following the active UI culture.

#### Scenario: German UI
- **GIVEN** the UI culture is German
- **WHEN** an authorized user opens `/users`
- **THEN** all labels, buttons and messages are German
