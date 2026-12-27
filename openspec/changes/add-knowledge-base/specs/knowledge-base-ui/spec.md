## ADDED Requirements

### Requirement: Manage knowledge base permission
The permission catalog SHALL contain "Manage knowledge base" in the category "System". Only signed-in users holding it SHALL access `/knowledge-base/new`, `/knowledge-base/{address}/edit` and `/knowledge-base/{address}/history` and its versions.

#### Scenario: Without permission
- **GIVEN** a user who holds every permission but not "Manage knowledge base"
- **WHEN** the user opens `/knowledge-base/new`
- **THEN** the access denied page is shown

### Requirement: Knowledge base navigation entry
The navigation SHALL show "Knowledge base" among the entries for daily work, leading to `/knowledge-base`, to every viewer who may read at least one page and to holders of "Manage knowledge base". Visitors who are not signed in SHALL see it when a page for everyone exists.

#### Scenario: No readable page
- **GIVEN** only a page for role "Staff"
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the navigation has no "Knowledge base" entry

#### Scenario: Public page
- **GIVEN** a page for everyone
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the navigation has a "Knowledge base" entry

### Requirement: Page tree and search
The page `/knowledge-base` SHALL show the pages the viewer may read as a tree: top-level pages, each with its child pages below, sorted by title. It SHALL offer a search field; with a search term it SHALL show the search results instead of the tree. Holders of "Manage knowledge base" SHALL be offered "New page".

#### Scenario: Tree
- **GIVEN** the pages "Machines" and its child "Laser cutter", both for everyone
- **WHEN** "jdoe" opens `/knowledge-base`
- **THEN** "Laser cutter" is shown below "Machines"

#### Scenario: Search
- **GIVEN** a page "Laser cutter" for everyone whose content contains "Wear goggles"
- **WHEN** "jdoe" searches for "goggles" on `/knowledge-base`
- **THEN** "Laser cutter" is shown as result

### Requirement: Page view
The page `/knowledge-base/{address}` SHALL show the title, the path of parent pages, the content, the child pages and the date of the last change. Holders of "Manage knowledge base" SHALL be offered edit, history and delete; delete SHALL ask for confirmation. A visitor who is not signed in SHALL get the sign-in page for a page they may not read; a signed-in user SHALL get a "page not found" notice, as for an unknown address.

#### Scenario: Parent path
- **GIVEN** the pages "Machines" and its child "Laser cutter", both for everyone
- **WHEN** "jdoe" opens `/knowledge-base/laser-cutter`
- **THEN** "Machines" is shown as parent with a link to `/knowledge-base/machines`

#### Scenario: Not readable
- **GIVEN** a page with address `staff-area` for role "Staff"
- **WHEN** "jdoe" without "Staff" opens `/knowledge-base/staff-area`
- **THEN** the "page not found" notice is shown

### Requirement: Edit a page
The form SHALL offer title, address (for new pages only, filled from the title until the user changes it), parent page, audience with the roles for "Selected roles", linked resources and the content with a toolbar for the supported formatting and for links. The toolbar SHALL offer only formatting that is kept when saving. Errors SHALL be shown at the field and nothing SHALL be saved while errors exist. After saving the page SHALL open.

#### Scenario: Save
- **WHEN** an authorized user saves the new page "Laser cutter safety" for everyone with content "Wear goggles"
- **THEN** `/knowledge-base/laser-cutter-safety` shows "Wear goggles"

### Requirement: Version history
The page `/knowledge-base/{address}/history` SHALL list the versions newest first with time and author. Opening a version SHALL show its title and content. Each older version SHALL offer "Restore", which SHALL ask for confirmation.

#### Scenario: History listed
- **GIVEN** the page "Laser cutter" with versions by "admin" and "assistant", "assistant" last
- **WHEN** an authorized user opens `/knowledge-base/laser-cutter/history`
- **THEN** the version by "assistant" is listed first

### Requirement: Linked pages on the booking page
After a resource is selected on the booking page, the pages linked to it that the user may read SHALL be shown as links that open in a new browser tab. With "any" of a group, the pages linked to any resource of the group SHALL be shown, each once.

#### Scenario: Instructions shown
- **GIVEN** the page "Laser cutter safety" for everyone linked to "Laser cutter"
- **WHEN** "jdoe" selects "Laser cutter" on `/book`
- **THEN** a link to "Laser cutter safety" is shown

### Requirement: Localized knowledge base pages
All fixed texts of the knowledge base pages SHALL be available in English and German.

#### Scenario: German
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/knowledge-base`
- **THEN** all labels are German
