## REMOVED Requirements

### Requirement: Navigation follows permissions
**Reason**: The collapsible group is replaced by a top-level section.
**Migration**: See "Administration section".

## ADDED Requirements

### Requirement: Administration section
The navigation SHALL show all its entries on the top level. Entries of management pages SHALL follow the entries for daily work in a section "Administration" that cannot be collapsed. Each page entry SHALL be shown only to users who hold its permission. The section SHALL be hidden when the user holds none of them.

#### Scenario: Permission-filtered menu
- **GIVEN** a user who holds only "Manage opening hours"
- **WHEN** the user opens `/`
- **THEN** the opening hours entry is shown and the roles entry is not

#### Scenario: No management permission
- **GIVEN** a user who holds no permission
- **WHEN** the user opens `/`
- **THEN** no "Administration" section is shown

#### Scenario: Entries without opening a group
- **GIVEN** a user who holds "Manage roles"
- **WHEN** the user opens `/`
- **THEN** the "Roles" entry is shown
