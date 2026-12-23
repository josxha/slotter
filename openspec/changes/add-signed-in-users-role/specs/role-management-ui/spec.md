## MODIFIED Requirements

### Requirement: Role list
Users with "Manage roles" SHALL see `/roles` listing all roles sorted by name, with `Administrator` first and `Signed-in users` second, showing name, number of members and the names of the role's permissions. For `Signed-in users` the list SHALL show "all signed-in users" instead of a number of members.

#### Scenario: List roles
- **GIVEN** roles `Administrator` (1 member) and "Student assistant" (3 members, "Manage opening hours")
- **WHEN** an authorized user opens `/roles`
- **THEN** `Administrator` is listed first with 1 member and "all permissions", then "Student assistant" with 3 members and "Manage opening hours"

#### Scenario: Role for signed-in users
- **GIVEN** `Signed-in users` holds "Book resources"
- **WHEN** an authorized user opens `/roles`
- **THEN** `Signed-in users` is listed second with "all signed-in users" and "Book resources"

### Requirement: Create and edit a role
An authorized user SHALL create and edit a role in one form: name and a choice of permissions, each with its description, grouped under the categories "Bookings", "Resources", "Users and roles" and "System". Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist. For `Administrator` the name and permissions SHALL be shown read-only. For `Signed-in users` the name SHALL be shown read-only.

#### Scenario: Create a role
- **WHEN** the user creates "Student assistant", checks "Manage opening hours" and saves
- **THEN** the role is saved and a success message is shown

#### Scenario: Permissions by category
- **WHEN** the user opens the role form
- **THEN** "Book for others" is listed under "Bookings" and "Manage opening hours" under "Resources"

#### Scenario: Duplicate name
- **WHEN** the user saves a role with the name of an existing role
- **THEN** an error is shown at the name field and the entered values remain

#### Scenario: Administrator read-only
- **WHEN** the user opens `Administrator`
- **THEN** name and permissions cannot be changed and all permissions are selected

#### Scenario: Grant a permission to all signed-in users
- **WHEN** the user opens `Signed-in users`, checks "Book resources" and saves
- **THEN** the role is saved, a success message is shown and the name cannot be changed

### Requirement: Manage members of a role
The role form SHALL list the role's members (user name, full name, email) and allow adding users found by a search over user name, first name, last name and email, with first and last name searchable together, case-insensitive including umlauts. Removing a member SHALL require confirming a dialog that names the user and the role. For `Signed-in users` the form SHALL show a hint that every signed-in user holds the role, instead of the member list and its actions.

#### Scenario: Add a member by full name
- **GIVEN** user "jdoe" with name "Jane Doe"
- **WHEN** the user searches "jane doe" in the role "Student assistant" and selects the result
- **THEN** "jdoe" is a member of "Student assistant" and a success message is shown

#### Scenario: Search excludes members
- **WHEN** the user searches for a user who already holds the role
- **THEN** that user is not offered as a result

#### Scenario: Confirm member removal
- **WHEN** the user removes "jdoe" from "Student assistant" and confirms the dialog
- **THEN** "jdoe" no longer holds the role

#### Scenario: Cancel member removal
- **WHEN** the user removes "jdoe" and cancels the dialog
- **THEN** "jdoe" still holds the role

#### Scenario: Non-administrator opens Administrator
- **GIVEN** a user who holds "Manage roles" but not `Administrator`
- **WHEN** the user opens `Administrator`
- **THEN** the members are listed without add and remove actions and a hint states that only administrators can change them

#### Scenario: Last administrator
- **GIVEN** `Administrator` has one member
- **WHEN** the user tries to remove that member
- **THEN** the rejection message is shown and the member remains

#### Scenario: Members of the role for signed-in users
- **WHEN** the user opens `Signed-in users`
- **THEN** a hint states that every signed-in user holds the role and no member list, search or remove action is shown

### Requirement: Delete a role from the UI
An authorized user SHALL delete a role other than `Administrator` and `Signed-in users` only after confirming a dialog that states the number of members who lose the role. `Administrator` and `Signed-in users` SHALL offer no delete action. A rejection because resources, role schedules, option values or events use the role (see access-control, "Delete a role") SHALL be shown with their names.

#### Scenario: Confirmed deletion
- **WHEN** the user deletes "Student assistant" (3 members) and confirms the dialog stating 3 members
- **THEN** the role disappears from the list and a success message is shown

#### Scenario: Cancelled deletion
- **WHEN** the user deletes "Student assistant" and cancels
- **THEN** the role still exists

#### Scenario: Role in use
- **GIVEN** "Laser cutter" is restricted to role "Laser"
- **WHEN** the user deletes "Laser" and confirms
- **THEN** an error names "Laser cutter" and "Laser" still exists

#### Scenario: No delete for built-in roles
- **WHEN** an authorized user opens `/roles`
- **THEN** `Administrator` and `Signed-in users` offer no delete action

### Requirement: Localized role pages
All texts of the role pages, including permission names, descriptions and validation messages, SHALL be available in English and German following the active UI culture. The role names `Administrator` and `Signed-in users` SHALL be shown as stored, not translated.

#### Scenario: German UI
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/roles`
- **THEN** all labels are German
