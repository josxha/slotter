## MODIFIED Requirements

### Requirement: Role list
Users with "Manage roles" SHALL see `/roles` listing all roles sorted by name, with `Administrator` first, showing name, number of members and the names of the role's permissions.

#### Scenario: List roles
- **GIVEN** roles `Administrator` (1 member) and "Student assistant" (3 members, "Manage opening hours")
- **WHEN** an authorized user opens `/roles`
- **THEN** `Administrator` is listed first with 1 member and "all permissions", then "Student assistant" with 3 members and "Manage opening hours"

### Requirement: Navigation follows permissions
The navigation SHALL group management pages under an entry "Administration". Each page entry SHALL be shown only to users who hold its permission. The group SHALL be hidden when the user holds none of them.

#### Scenario: Permission-filtered menu
- **GIVEN** a user who holds only "Manage opening hours"
- **WHEN** the user opens the "Administration" group
- **THEN** the opening hours entry is shown and the roles entry is not

#### Scenario: No management permission
- **GIVEN** a user who holds no permission
- **WHEN** the user opens `/`
- **THEN** no "Administration" group is shown

#### Scenario: Current page inside the group
- **WHEN** a user opens a page of the "Administration" group
- **THEN** the group is expanded

### Requirement: Localized role pages
All texts of the role pages, including permission names, descriptions and validation messages, SHALL be available in English and German following the active UI culture. The role name `Administrator` SHALL be shown as stored, not translated.

#### Scenario: German UI
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/roles`
- **THEN** all labels are German
