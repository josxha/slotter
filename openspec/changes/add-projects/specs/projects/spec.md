## ADDED Requirements

### Requirement: Project permissions
The permission catalog SHALL contain "Create projects" and "Moderate projects" in the category "Projects". "Create projects" SHALL allow creating project pages and rebuilds. "Moderate projects" SHALL allow editing, deleting and changing the members of every project page. Reading project pages SHALL need no permission.

#### Scenario: Create without permission
- **GIVEN** "jdoe" holds no permission
- **WHEN** "jdoe" creates a project page
- **THEN** the creation is rejected

### Requirement: Project data
A project page SHALL have a title (required, at most 200 characters after trimming), formatted content (at most 200,000 characters), a visibility and one or more members. Titles need not be unique. Content SHALL follow the content formatting rules of wiki pages; other markup SHALL be removed when a page is saved.

#### Scenario: Missing title
- **WHEN** a user saves a project page without title
- **THEN** the save is rejected with the message that the title is required

#### Scenario: Script removed
- **WHEN** a project page whose content contains a script element and a bold "Sand the edges" is saved
- **THEN** the stored content contains the bold "Sand the edges" and no script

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

### Requirement: Last member
Removing the last member, also by leaving, SHALL be rejected with the message that a project needs at least one member and can be deleted instead.

#### Scenario: Last member leaves
- **GIVEN** the project "Laser-cut box" with the only member "jdoe"
- **WHEN** "jdoe" leaves "Laser-cut box"
- **THEN** the removal is rejected with the message that a project needs at least one member

### Requirement: Rebuild a project
A user holding "Create projects" who may read a project page SHALL be able to create a rebuild of it. A rebuild SHALL be a project page of its own whose creator is its first member; it SHALL start with the title and content of the original and link to the original. A rebuild MAY itself be rebuilt.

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
A search SHALL find the project pages the user may read whose title or text contains the search term, ignoring case and markup. Results SHALL be sorted by the time of the last change, newest first. The search MAY be limited to the projects the user is a member of.

#### Scenario: Found by content
- **GIVEN** the public project "Laser-cut box" whose content contains "plywood"
- **WHEN** "anna" searches projects for "plywood"
- **THEN** the result is "Laser-cut box"

#### Scenario: Own projects only
- **GIVEN** the public projects "Laser-cut box" with member "jdoe" and "Printed enclosure" with member "anna"
- **WHEN** "anna" searches her own projects without search term
- **THEN** the result is "Printed enclosure"

### Requirement: Concurrent project changes
Saving a project page SHALL be rejected with the message that the page was changed in the meantime when someone else saved it after the user opened it.

#### Scenario: Changed in the meantime
- **GIVEN** "jdoe" and "anna", both members, open the project "Laser-cut box" for editing
- **AND** "anna" saves it
- **WHEN** "jdoe" saves it
- **THEN** the save is rejected with the message that the page was changed in the meantime

### Requirement: Delete a project
Deleting a project page SHALL delete its memberships. Its rebuilds SHALL stay and lose the link to the original.

#### Scenario: Original deleted
- **GIVEN** the project "Laser-cut box" and its rebuild by "anna"
- **WHEN** a member deletes "Laser-cut box"
- **THEN** the rebuild by "anna" still exists and is no rebuild

### Requirement: Projects of deleted accounts
When an account is deleted, its memberships SHALL be removed. Project pages without remaining members SHALL be deleted as described for deleting a project.

#### Scenario: Shared project kept
- **GIVEN** the project "Laser-cut box" with members "jdoe" and "anna"
- **WHEN** the account "jdoe" is deleted
- **THEN** "Laser-cut box" exists with the only member "anna"

#### Scenario: Sole member deleted
- **GIVEN** the project "Printed enclosure" with the only member "anna"
- **WHEN** the account "anna" is deleted
- **THEN** "Printed enclosure" no longer exists

### Requirement: Log project changes
Creating, rebuilding, changing and deleting a project page and adding and removing members SHALL be recorded in the event log with the title and, for member changes, the member.

#### Scenario: Member added
- **GIVEN** the project "Laser-cut box" with member "jdoe"
- **WHEN** "jdoe" adds "anna" as member
- **THEN** the event log contains "Project member added" with "Laser-cut box" and "anna"
