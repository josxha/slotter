## ADDED Requirements

### Requirement: Projects navigation entry
The navigation SHALL show "Projects" among the entries for daily work, leading to `/projects`, to every signed-in user. Visitors who are not signed in SHALL see it when a public project page exists.

#### Scenario: No public project
- **GIVEN** only a project visible to all signed-in users
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the navigation has no "Projects" entry

#### Scenario: Signed in
- **WHEN** "jdoe" opens `/`
- **THEN** the navigation has a "Projects" entry

### Requirement: Project list
The page `/projects` SHALL list the project pages the viewer may read with title, members, date of the last change and, for rebuilds, the title of the original when readable. It SHALL offer a search field and, for signed-in users, "Only my projects". Holders of "Create projects" SHALL be offered "New project".

#### Scenario: Rebuild marked
- **GIVEN** the public project "Laser-cut box" and its public rebuild "Laser-cut box v2"
- **WHEN** "jdoe" opens `/projects`
- **THEN** "Laser-cut box v2" is shown as rebuild of "Laser-cut box"

#### Scenario: New project without permission
- **GIVEN** "jdoe" holds no permission
- **WHEN** "jdoe" opens `/projects`
- **THEN** "New project" is not offered

### Requirement: Project page
The page `/projects/{id}` SHALL show the title, the members (or that the project has no members), the content, the bill of materials with name, description, count and web link, the date of the last change, the original if it is a rebuild, and its rebuilds. A signed-in user who may not read the page SHALL get a "page not found" notice, as for an unknown id; a visitor who is not signed in SHALL get the sign-in page.

#### Scenario: Rebuilds listed
- **GIVEN** the public project "Laser-cut box" and its public rebuild "Laser-cut box v2"
- **WHEN** "jdoe" opens the project page "Laser-cut box"
- **THEN** a link to "Laser-cut box v2" is shown

#### Scenario: Bill of materials shown
- **GIVEN** the public project "Laser-cut box" with the item "Plywood 3 mm", count 2 and web link `https://example.org/plywood`
- **WHEN** "jdoe" opens the project page "Laser-cut box"
- **THEN** "Plywood 3 mm" is shown with count 2 and a link to `https://example.org/plywood`

### Requirement: Project page actions
Users who may change the project page SHALL be offered edit, members, history and delete; delete SHALL ask for confirmation. Holders of "Create projects" SHALL be offered "Rebuild".

#### Scenario: Not a member
- **GIVEN** the public project "Laser-cut box" with member "anna"
- **WHEN** "jdoe" opens the project page "Laser-cut box"
- **THEN** no edit action is offered

### Requirement: Project form
The form at `/projects/new`, `/projects/{id}/edit` and `/projects/{id}/rebuild` SHALL offer title, visibility, the content with the editor of wiki pages and the bill of materials, where items can be added, changed, moved and removed. A rebuild form SHALL start with the original's title, content and bill of materials and name the original. Errors SHALL be shown at the field and nothing SHALL be saved while errors exist. After saving, the project page SHALL open.

#### Scenario: Save
- **GIVEN** "jdoe" holds "Create projects"
- **WHEN** "jdoe" saves the new project "Laser-cut box" with content "Cut from 3 mm plywood" on `/projects/new`
- **THEN** the project page "Laser-cut box" shows "Cut from 3 mm plywood"

#### Scenario: Rebuild form prefilled
- **GIVEN** the public project "Laser-cut box" with content "Cut from 3 mm plywood"
- **AND** "anna" holds "Create projects"
- **WHEN** "anna" opens the rebuild form of "Laser-cut box"
- **THEN** the content field contains "Cut from 3 mm plywood"

### Requirement: Manage members
Members and holders of "Moderate projects" SHALL add members with a user field and remove members on the project page; removing SHALL ask for confirmation. A member SHALL be offered "Leave project".

#### Scenario: Add member
- **GIVEN** the project "Laser-cut box" with member "jdoe"
- **WHEN** "jdoe" adds "anna" on the project page "Laser-cut box"
- **THEN** "anna" is shown as member

### Requirement: Project history
The page `/projects/{id}/history` SHALL list the versions newest first with time and author, for everyone who may read the project page. Opening a version SHALL show its title, content and bill of materials. Users who may change the page SHALL be offered "Restore" for each older version, which SHALL ask for confirmation.

#### Scenario: History listed
- **GIVEN** the public project "Laser-cut box" with versions by "jdoe" and "anna", "anna" last
- **WHEN** "jdoe" opens the history of "Laser-cut box"
- **THEN** the version by "anna" is listed first

### Requirement: Localized project pages
All fixed texts of the project pages SHALL be available in English and German.

#### Scenario: German
- **GIVEN** the UI language is German
- **WHEN** "jdoe" opens `/projects`
- **THEN** all labels are German
