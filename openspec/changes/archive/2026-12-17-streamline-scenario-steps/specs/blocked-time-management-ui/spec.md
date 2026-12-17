## MODIFIED Requirements

### Requirement: Manage blocked times permission
The permission catalog SHALL contain "Manage blocked times". Only signed-in users holding it SHALL access `/blocked-times` and its subpages. It SHALL be independent of "Manage resources".

#### Scenario: Without permission
- **GIVEN** a user who holds "Manage resources" but not "Manage blocked times"
- **WHEN** the user opens `/blocked-times`
- **THEN** the access denied page is shown

### Requirement: Navigation entry
The administration navigation SHALL show "Blocked times" to users with "Manage blocked times".

#### Scenario: Entry shown
- **GIVEN** a user who holds only "Manage blocked times"
- **WHEN** the user opens any page
- **THEN** the administration navigation shows "Blocked times" only

### Requirement: Localized blocked time pages
All texts of the blocked time pages SHALL be available in English and German. Dates and times SHALL be local wall-clock times of the installation.

#### Scenario: German page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/blocked-times`
- **THEN** all labels are German
