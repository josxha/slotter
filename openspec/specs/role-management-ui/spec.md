# role-management-ui Specification

## Purpose

Defines the pages to manage roles, their permissions and members, and how navigation reflects a user's permissions.

## Requirements

### Requirement: Role list
Users with "Manage roles" or "Manage role members" SHALL see the navigation entry "Roles" and `/roles` listing all roles sorted by name, with `Administrator` first and `Signed-in users` second, showing name, number of members and the names of the role's permissions. For `Signed-in users` the list SHALL show "all signed-in users" instead of a number of members.

#### Scenario: List roles
- **GIVEN** roles `Administrator` (1 member) and "Student assistant" (3 members, "Manage opening hours")
- **WHEN** an authorized user opens `/roles`
- **THEN** `Administrator` is listed first with 1 member and "all permissions", then "Student assistant" with 3 members and "Manage opening hours"

#### Scenario: Member manager opens a role
- **GIVEN** a user who holds "Manage role members" but not "Manage roles"
- **WHEN** the user opens `/roles` and the role "Student assistant"
- **THEN** no "New role", copy or delete actions are offered, name and permissions cannot be changed, and members can be added

#### Scenario: Role for signed-in users
- **GIVEN** `Signed-in users` holds "Book resources"
- **WHEN** an authorized user opens `/roles`
- **THEN** `Signed-in users` is listed second with "all signed-in users" and "Book resources"

### Requirement: Create and edit a role
An authorized user SHALL create and edit a role in one form: name and a choice of permissions, each with its description, grouped under the categories "Bookings", "Resources", "Users and roles" and "System". Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist. The name of a built-in role (access-control, "Built-in roles") SHALL be read-only, for `Administrator` also its permissions, and for users without "Manage roles" name and permissions.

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
The role form SHALL list the role's members (user name, full name, email) and allow adding users found by searching user name, first name, last name and email, first and last name together, case-insensitive including umlauts. Removing a member SHALL require confirming a dialog naming user and role. Users who may not change the members (see access-control) SHALL see them without actions and a hint. For `Signed-in users` a hint that every signed-in user holds the role SHALL replace the list.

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
- **GIVEN** a user who holds "Manage role members" but not `Administrator`
- **WHEN** the user opens `Administrator`
- **THEN** the members are listed without add and remove actions and a hint states that only administrators can change them

#### Scenario: Without member permission
- **GIVEN** a user who holds "Manage roles" but not "Manage role members"
- **WHEN** the user opens the role "Student assistant"
- **THEN** the members are listed without add and remove actions and a hint states that "Manage role members" is needed

#### Scenario: Last administrator
- **GIVEN** `Administrator` has one member
- **WHEN** the user tries to remove that member
- **THEN** the rejection message is shown and the member remains

#### Scenario: Members of the role for signed-in users
- **WHEN** the user opens `Signed-in users`
- **THEN** a hint states that every signed-in user holds the role and no member list, search or remove action is shown

### Requirement: Delete a role from the UI
An authorized user SHALL delete a role that is not built in only after confirming a dialog that states the number of members who lose the role. Built-in roles SHALL offer no delete action. A rejection because resources, role schedules, option values or events use the role (see access-control, "Delete a role") SHALL be shown with their names.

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
All texts of the role pages, including permission names, descriptions and validation messages, SHALL be available in English and German following the active UI culture. The names of built-in roles SHALL be shown as stored, not translated.

#### Scenario: German UI
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/roles`
- **THEN** all labels are German

### Requirement: Copy a role
The role list SHALL offer "copy" for every role that is not built in. It SHALL open the new role form filled with the permissions of that role that the user holds, with a hint if some were left out, and the name followed by "(copy)", without members. Nothing SHALL be saved until the user saves the form.

#### Scenario: Similar role
- **GIVEN** a role "Tutor" with "Book resources" and "View bookings" and three members
- **WHEN** the user chooses "copy", renames it to "Senior tutor" and saves
- **THEN** "Senior tutor" exists with the same permissions and no members

#### Scenario: Permission the user does not hold
- **GIVEN** a role "Office" with "Manage users" and "View bookings", and a user with "Manage roles" and "View bookings" but not "Manage users"
- **WHEN** the user chooses "copy" on "Office"
- **THEN** the form has only "View bookings" selected and shows that some permissions were not copied

### Requirement: Page and search members
The member list of a role SHALL be sorted by user name and show 25 members per page. A search field SHALL filter it by user name, first name, last name and email, case-insensitive, with first and last name searchable together. Removing a member SHALL work from a filtered list.

#### Scenario: Many members
- **GIVEN** the role "Basic access" has 60 members
- **WHEN** the user opens the role "Basic access"
- **THEN** 25 members are listed and further pages are offered

#### Scenario: Search a member
- **GIVEN** the role "Basic access" has 60 members, among them "jdoe" with name "Jane Doe"
- **WHEN** the user searches "jane doe" in the members of "Basic access"
- **THEN** only "jdoe" is listed

#### Scenario: Remove from the filtered list
- **GIVEN** the role "Basic access" has 60 members, among them "jdoe"
- **WHEN** the user searches "jdoe" in the members of "Basic access", removes "jdoe" and confirms the dialog
- **THEN** "jdoe" no longer holds the role

### Requirement: Navigation categories
The navigation SHALL show all entries on the top level, without submenus. Entries for daily work SHALL come first without a heading. Management entries SHALL follow under the headings "Resources" (resources, resource groups, options, opening hours), "Users and roles" (users, roles) and "System" (announcements, event log, data cleanup). Each entry SHALL be shown only to users who may open its page; a heading SHALL be hidden when none of its entries is shown.

#### Scenario: Permission-filtered menu
- **GIVEN** a user who holds only "Manage opening hours"
- **WHEN** the user opens `/`
- **THEN** the opening hours entry is shown and the roles entry is not

#### Scenario: No management permission
- **GIVEN** a user who holds no permission
- **WHEN** the user opens `/`
- **THEN** no category heading is shown

#### Scenario: Entries without opening a group
- **GIVEN** a user who holds "Manage roles"
- **WHEN** the user opens `/`
- **THEN** the "Roles" entry is shown under the heading "Users and roles"

#### Scenario: Roles entry for member managers
- **GIVEN** a user who holds only "Manage role members"
- **WHEN** the user opens `/`
- **THEN** the "Roles" entry is shown under the heading "Users and roles"
