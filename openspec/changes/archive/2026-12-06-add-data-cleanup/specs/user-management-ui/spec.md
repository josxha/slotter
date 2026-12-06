## MODIFIED Requirements

### Requirement: User list
Users with "manage users" SHALL see page `/users` listing accounts sorted by user name with user name, full name, email, login method, status, roles and last activity (date, or "never"), 50 per page, and a search over user name, email and full name (case-insensitive, as the role member search). The page SHALL require the permission; others get the access denied page.

#### Scenario: Search
- **GIVEN** accounts "jdoe" (Jane Doe) and "ben"
- **WHEN** the user searches "jane"
- **THEN** only "jdoe" is listed

#### Scenario: No permission
- **WHEN** a user without "manage users" opens `/users`
- **THEN** the access denied page is shown

### Requirement: Delete dialog
Deleting an account SHALL require confirming a dialog that names the account, states that deletion cannot be undone and offers the choice "Keep bookings and registrations anonymized" (default) or "Delete bookings and registrations". The own account SHALL offer no delete action.

#### Scenario: Confirmed deletion
- **WHEN** the user deletes "ben", keeps the default and confirms
- **THEN** "ben" disappears from the list and a success message is shown

#### Scenario: Cancelled deletion
- **WHEN** the user cancels the dialog
- **THEN** "ben" still exists
