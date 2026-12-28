# projects-ui Specification

## Purpose

Pages to list, read, write and rebuild projects, manage their members and browse their history.

## Requirements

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
The page `/projects` SHALL show the project pages the viewer may read as a grid of cards, each with title, members, date of the last change and, for rebuilds, the title of the original when readable. It SHALL offer a search field and, for signed-in users, a member filter with a user field and "Only my projects". Holders of "Create projects" SHALL be offered "New project".

#### Scenario: Rebuild marked
- **GIVEN** the public project "Laser-cut box" and its public rebuild "Laser-cut box v2"
- **WHEN** "jdoe" opens `/projects`
- **THEN** "Laser-cut box v2" is shown as rebuild of "Laser-cut box"

#### Scenario: New project without permission
- **GIVEN** "jdoe" holds no permission
- **WHEN** "jdoe" opens `/projects`
- **THEN** "New project" is not offered

#### Scenario: Member filter
- **GIVEN** the public projects "Laser-cut box" with member "jdoe" and "Printed enclosure" with member "anna"
- **WHEN** "ben" filters `/projects` by member "anna"
- **THEN** only "Printed enclosure" is shown

### Requirement: Project page
The page `/projects/{id}` SHALL show below the title the members (or that the project has no members) and, if it is a rebuild, a note naming the original; then the content, the bill of materials with name, description, count and web link, and the date of the last change; at the bottom its rebuilds. A signed-in user who may not read the page SHALL get a "page not found" notice, as for an unknown id; a visitor who is not signed in SHALL get the sign-in page.

#### Scenario: Rebuilds listed
- **GIVEN** the public project "Laser-cut box" and its public rebuild "Laser-cut box v2"
- **WHEN** "jdoe" opens the project page "Laser-cut box"
- **THEN** a link to "Laser-cut box v2" is shown

#### Scenario: Bill of materials shown
- **GIVEN** the public project "Laser-cut box" with the item "Plywood 3 mm", count 2 and web link `https://example.org/plywood`
- **WHEN** "jdoe" opens the project page "Laser-cut box"
- **THEN** "Plywood 3 mm" is shown with count 2 and a link to `https://example.org/plywood`

### Requirement: Project page actions
The page SHALL NOT change members. Users who may change the project page SHALL be offered edit, history and delete; delete SHALL ask for confirmation. Holders of "Create projects" SHALL be offered "Rebuild".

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

### Requirement: Content template
The form for a new project SHALL start with a content template in the user's language: the sections "Overview", "Machines and tools", "Steps" with a numbered list, and "Tips", each with a short hint what to write. Users SHALL be able to change or replace it. A rebuild form SHALL start with the original's content instead.

#### Scenario: Template for a new project
- **GIVEN** "jdoe" holds "Create projects"
- **WHEN** "jdoe" opens `/projects/new`
- **THEN** the content field contains "Steps"

### Requirement: Manage members
The project form SHALL show the members and let members and holders of "Moderate projects" add members with a user field and remove them; member changes SHALL be saved with the form. A new project SHALL always have its creator as member. Saving a form that removes the user's own membership or the last member SHALL ask for confirmation.

#### Scenario: Add member
- **GIVEN** the project "Laser-cut box" with member "jdoe"
- **WHEN** "jdoe" adds "anna" in the form of "Laser-cut box" and saves
- **THEN** the project page "Laser-cut box" shows "anna" as member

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
