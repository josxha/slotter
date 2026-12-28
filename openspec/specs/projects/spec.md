# projects Specification

## Purpose

Project pages that users write about what they built: content, bill of materials, members, versions and rebuilds of other projects.

## Requirements

### Requirement: Project permissions
The permission catalog SHALL contain "Create projects" and "Moderate projects" in the category "Projects". "Create projects" SHALL allow creating project pages and rebuilds. "Moderate projects" SHALL allow editing, deleting and changing the members of every project page. Reading project pages SHALL need no permission.

#### Scenario: Create without permission
- **GIVEN** "jdoe" holds no permission
- **WHEN** "jdoe" creates a project page
- **THEN** the creation is rejected

### Requirement: Project data
A project page SHALL have a title (required, at most 200 characters after trimming), formatted content (at most 200,000 characters), a visibility, a bill of materials and zero or more members. Titles need not be unique. Content SHALL follow the content formatting rules of wiki pages; other markup SHALL be removed when a page is saved.

#### Scenario: Missing title
- **WHEN** a user saves a project page without title
- **THEN** the save is rejected with the message that the title is required

#### Scenario: Script removed
- **WHEN** a project page whose content contains a script element and a bold "Sand the edges" is saved
- **THEN** the stored content contains the bold "Sand the edges" and no script

### Requirement: Bill of materials
The bill of materials SHALL be an ordered list of items. Each item SHALL have a name (required, at most 200 characters after trimming), a description (optional, at most 1,000 characters), a count (whole number from 1 to 100,000, default 1) and a web link (optional, an absolute `http` or `https` URL, at most 2,000 characters). The order SHALL be kept as entered.

#### Scenario: Item saved
- **WHEN** "jdoe" saves the project "Laser-cut box" with the item "Plywood 3 mm", count 2 and web link `https://example.org/plywood`
- **THEN** the bill of materials of "Laser-cut box" contains "Plywood 3 mm" with count 2 and web link `https://example.org/plywood`

#### Scenario: Invalid web link
- **WHEN** "jdoe" saves a project with an item whose web link is `javascript:alert(1)`
- **THEN** the save is rejected with a message at the web link

#### Scenario: Item without name
- **WHEN** "jdoe" saves a project with an item without name
- **THEN** the save is rejected with the message that the name is required

### Requirement: Project visibility
The visibility SHALL be "Public" (also visitors who are not signed in) or "All signed-in users", default "All signed-in users". Members and holders of "Moderate projects" SHALL read every project page.

#### Scenario: Signed-in only
- **GIVEN** the project "Laser-cut box" visible to all signed-in users
- **WHEN** a visitor who is not signed in opens the project page "Laser-cut box"
- **THEN** the sign-in page is shown

### Requirement: Project members
The user who creates a project page SHALL become its first member. Members SHALL be able to edit the page, add and remove members and delete the page; there SHALL be no differences in rights between members. Other users SHALL NOT change the page unless they hold "Moderate projects".

#### Scenario: Creator is member
- **GIVEN** "jdoe" holds "Create projects"
- **WHEN** "jdoe" creates the project "Laser-cut box"
- **THEN** "jdoe" is the only member of "Laser-cut box"

#### Scenario: Added member edits
- **GIVEN** the project "Laser-cut box" with member "jdoe"
- **AND** "jdoe" adds "anna" as member
- **WHEN** "anna" changes the content of "Laser-cut box"
- **THEN** the change is saved

#### Scenario: Non-member edits
- **GIVEN** the project "Laser-cut box" with member "jdoe"
- **WHEN** "anna", who holds "Create projects", changes the content of "Laser-cut box"
- **THEN** the change is rejected

### Requirement: Projects without members
Removing the last member, also by leaving, SHALL keep the project page without members. When a project page loses its last member, the authors of all its versions SHALL be removed; versions without author SHALL show "anonymous". A project page without members SHALL be changed only by holders of "Moderate projects".

#### Scenario: Last member leaves
- **GIVEN** the project "Laser-cut box" with the only member "jdoe"
- **WHEN** "jdoe" leaves "Laser-cut box"
- **THEN** "Laser-cut box" exists without members
- **AND** its versions show the author "anonymous"

#### Scenario: Names kept while members remain
- **GIVEN** the project "Laser-cut box" with members "jdoe" and "anna" and a version by "jdoe"
- **WHEN** "jdoe" leaves "Laser-cut box"
- **THEN** the version shows the author "jdoe"

### Requirement: Rebuild a project
A user holding "Create projects" who may read a project page SHALL be able to create a rebuild of it. A rebuild SHALL be a project page of its own whose creator is its first member; it SHALL start with the title, content and bill of materials of the original and link to the original. A rebuild MAY itself be rebuilt.

#### Scenario: Rebuild
- **GIVEN** the public project "Laser-cut box" with member "jdoe" and content "Cut from 3 mm plywood"
- **AND** "anna" holds "Create projects"
- **WHEN** "anna" rebuilds "Laser-cut box"
- **THEN** a new project "Laser-cut box" with the only member "anna" and content "Cut from 3 mm plywood" exists
- **AND** it is a rebuild of the original "Laser-cut box"

### Requirement: Rebuilds of a project
For a project page, its rebuilds the user may read SHALL be offered, newest first. For a rebuild, the original SHALL be offered when the user may read it.

#### Scenario: Original lists rebuilds
- **GIVEN** the public project "Laser-cut box" and its public rebuild by "anna"
- **WHEN** "jdoe" asks for the rebuilds of "Laser-cut box"
- **THEN** the rebuild by "anna" is offered

#### Scenario: Original not readable
- **GIVEN** the project "Laser-cut box" visible to all signed-in users and its public rebuild
- **WHEN** a visitor who is not signed in opens the rebuild
- **THEN** no link to the original is shown

### Requirement: Search projects
A search SHALL find the project pages the user may read whose title or text contains the search term, ignoring case and markup. Results SHALL be sorted by the time of the last change, newest first. The search MAY be limited to the projects the user is a member of, and to the projects a chosen user is a member of.

#### Scenario: Found by content
- **GIVEN** the public project "Laser-cut box" whose content contains "plywood"
- **WHEN** "anna" searches projects for "plywood"
- **THEN** the result is "Laser-cut box"

#### Scenario: Own projects only
- **GIVEN** the public projects "Laser-cut box" with member "jdoe" and "Printed enclosure" with member "anna"
- **WHEN** "anna" searches her own projects without search term
- **THEN** the result is "Printed enclosure"

#### Scenario: Filtered by member
- **GIVEN** the public projects "Laser-cut box" with member "jdoe" and "Printed enclosure" with member "anna"
- **WHEN** "ben" searches the projects of member "jdoe" without search term
- **THEN** the result is "Laser-cut box"

### Requirement: Project versions
Each save that creates a project page or changes its title, content or bill of materials SHALL keep a version with title, content, bill of materials, author and time. A rebuild SHALL start with one version by its creator. Versions SHALL be kept until the page is deleted.

#### Scenario: Version on change
- **GIVEN** the project "Laser-cut box" with one version
- **WHEN** "jdoe" changes its content
- **THEN** the project has two versions and the newest has the author "jdoe"

#### Scenario: No version without content change
- **GIVEN** the project "Laser-cut box" with one version
- **WHEN** "jdoe" changes only its visibility
- **THEN** the project has one version

### Requirement: Restore a project version
Users who may change a project page SHALL restore an older version. Restoring SHALL set title, content and bill of materials to those of the version and keep this as a new version by the restoring user.

#### Scenario: Restore
- **GIVEN** the project "Laser-cut box" whose first version contains "plywood" and whose current content does not
- **WHEN** "jdoe" restores the first version
- **THEN** the current content contains "plywood"
- **AND** the newest version has the author "jdoe"

### Requirement: Concurrent project changes
Saving a project page SHALL be rejected with the message that the page was changed in the meantime when someone else saved or restored it after the user opened it.

#### Scenario: Changed in the meantime
- **GIVEN** "jdoe" and "anna", both members, open the project "Laser-cut box" for editing
- **AND** "anna" saves it
- **WHEN** "jdoe" saves it
- **THEN** the save is rejected with the message that the page was changed in the meantime

### Requirement: Delete a project
Deleting a project page SHALL delete its memberships and versions. Its rebuilds SHALL stay and lose the link to the original.

#### Scenario: Original deleted
- **GIVEN** the project "Laser-cut box" and its rebuild by "anna"
- **WHEN** a member deletes "Laser-cut box"
- **THEN** the rebuild by "anna" still exists and is no rebuild

### Requirement: Projects of deleted accounts
When an account is deleted, its memberships SHALL be removed. Its project pages SHALL stay, also when no member remains. Its versions SHALL stay and show "anonymous" as author.

#### Scenario: Shared project kept
- **GIVEN** the project "Laser-cut box" with members "jdoe" and "anna"
- **WHEN** the account "jdoe" is deleted
- **THEN** "Laser-cut box" exists with the only member "anna"

#### Scenario: Sole member deleted
- **GIVEN** the project "Printed enclosure" with the only member "anna"
- **WHEN** the account "anna" is deleted
- **THEN** "Printed enclosure" exists without members
- **AND** its versions show the author "anonymous"

### Requirement: Log project changes
Creating, rebuilding, changing, restoring and deleting a project page and adding and removing members SHALL be recorded in the event log with the title and, for member changes, the member.

#### Scenario: Member added
- **GIVEN** the project "Laser-cut box" with member "jdoe"
- **WHEN** "jdoe" adds "anna" as member
- **THEN** the event log contains "Project member added" with "Laser-cut box" and "anna"
