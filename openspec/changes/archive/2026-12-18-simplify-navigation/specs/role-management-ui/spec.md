## REMOVED Requirements

### Requirement: Navigation follows permissions
**Reason**: The collapsible group is replaced by top-level entries under category headings.
**Migration**: See "Navigation categories".

## ADDED Requirements

### Requirement: Navigation categories
The navigation SHALL show all entries on the top level, without submenus. Entries for daily work SHALL come first without a heading. Management entries SHALL follow under the headings "Resources" (resources, resource groups, options, opening hours), "Users and roles" (users, roles) and "System" (announcements, event log, data cleanup). Each entry SHALL be shown only to users who hold its permission; a heading SHALL be hidden when none of its entries is shown.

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
