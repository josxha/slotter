## MODIFIED Requirements

### Requirement: Role list
Users with "Manage roles" or "Manage role members" SHALL see the navigation entry "Roles" and `/roles` listing all roles sorted by name, with `Administrator` first, showing name, number of members and the names of the role's permissions.

#### Scenario: List roles
- **GIVEN** roles `Administrator` (1 member) and "Student assistant" (3 members, "Manage opening hours")
- **WHEN** an authorized user opens `/roles`
- **THEN** `Administrator` is listed first with 1 member and "all permissions", then "Student assistant" with 3 members and "Manage opening hours"

#### Scenario: Member manager opens a role
- **GIVEN** a user who holds "Manage role members" but not "Manage roles"
- **WHEN** the user opens `/roles` and the role "Student assistant"
- **THEN** no "New role", copy or delete actions are offered, name and permissions cannot be changed, and members can be added

### Requirement: Create and edit a role
An authorized user SHALL create and edit a role in one form: name and a choice of permissions, each with its description, grouped under the categories "Bookings", "Resources", "Users and roles" and "System". Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist. For `Administrator`, and for users without "Manage roles", the name and permissions SHALL be shown read-only.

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


### Requirement: Manage members of a role
The role form SHALL list the role's members (user name, full name, email) and allow adding users found by a search over user name, first name, last name and email, with first and last name searchable together, case-insensitive including umlauts. Removing a member SHALL require confirming a dialog that names the user and the role. Users without "Manage role members" or who may not change the members of the role (see access-control) SHALL see the members without add and remove actions and a hint.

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
