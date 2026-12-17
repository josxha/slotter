## MODIFIED Requirements

### Requirement: User list
Users with "Manage users" SHALL see page `/users` listing accounts sorted by user name with user name, full name, email, login method, status, roles and last activity (date, or "never"), 50 per page, and a search over user name, email and full name (case-insensitive, as the role member search). The page SHALL require the permission; others get the access denied page.

#### Scenario: Search
- **GIVEN** accounts "jdoe" (Jane Doe) and "ben"
- **WHEN** the user searches "jane"
- **THEN** only "jdoe" is listed

#### Scenario: No permission
- **WHEN** a user without "Manage users" opens `/users`
- **THEN** the access denied page is shown

### Requirement: Create form
The page SHALL offer "New user" with fields user name, email, first name, last name, one field per defined attribute, a role selection (only with "Manage roles"; roles with permissions the user does not hold cannot be selected), and a choice "Send invitation" (default) or "Set password"; "Set password" shows the password field. A hint SHALL state that the invitation asks the user to set a password.

#### Scenario: Create with invitation
- **WHEN** the user fills user name and email, keeps "Send invitation" and saves
- **THEN** the account is created and the message states that the invitation was sent

### Requirement: Navigation entry
The "Administration" group SHALL contain an entry "Users" shown only to users with "Manage users".

#### Scenario: Entry visible
- **GIVEN** a user whose role has "Manage users"
- **WHEN** the user opens the "Administration" group
- **THEN** the "Users" entry is shown

