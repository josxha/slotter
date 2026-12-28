# wiki-ui Specification

## Purpose

Wiki pages in the browser: start page with section cards, page view with page menu, resource overview pages, edit form, history, export and print.

## Requirements

### Requirement: Manage wiki permission
The permission catalog SHALL contain "Manage wiki" in the category "System". Only signed-in users holding it SHALL access `/wiki/new`, `/wiki/{address}/edit` and `/wiki/{address}/history` and its versions.

#### Scenario: Without permission
- **GIVEN** a user who holds every permission but not "Manage wiki"
- **WHEN** the user opens `/wiki/new`
- **THEN** the access denied page is shown

### Requirement: Wiki navigation entry
The navigation SHALL show "Wiki" among the entries for daily work, leading to `/wiki`, to every viewer who may read at least one page, resource overview pages included, and to holders of "Manage wiki". Visitors who are not signed in SHALL see it when a public page exists.

#### Scenario: No readable page
- **GIVEN** only a page for role "Staff"
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the navigation has no "Wiki" entry

#### Scenario: Public page
- **GIVEN** a public page
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the navigation has a "Wiki" entry

### Requirement: Sections and search
The page `/wiki` SHALL show a card for each top-level page the viewer may read, sorted by title, with the beginning of its text and links to its readable child pages, and for signed-in viewers a card "Resources" with links to the overview pages of all resources. It SHALL offer a search field; with a search term it SHALL show the search results instead of the cards. Holders of "Manage wiki" SHALL be offered "New page".

#### Scenario: Sections
- **GIVEN** the public pages "Machines" with content "Our machines" and its child "Laser cutter"
- **WHEN** "jdoe" opens `/wiki`
- **THEN** the card "Machines" shows "Our machines" and a link to "Laser cutter"

#### Scenario: Resources card
- **GIVEN** the resource "Laser cutter"
- **WHEN** "jdoe" opens `/wiki`
- **THEN** the card "Resources" shows a link to "Laser cutter"

#### Scenario: Search
- **GIVEN** a public page "Laser cutter" whose content contains "Wear goggles"
- **WHEN** "jdoe" searches for "goggles" on `/wiki`
- **THEN** "Laser cutter" is shown as result

### Requirement: Page view
The page `/wiki/{address}` SHALL show the title, the path of parent pages (starting with the overview page of its resource, if any), the content and the date of the last change. Holders of "Manage wiki" SHALL be offered edit, history and delete; delete SHALL ask for confirmation. A visitor who is not signed in SHALL get the sign-in page for a page they may not read; a signed-in user SHALL get a "page not found" notice, as for an unknown address.

#### Scenario: Parent path
- **GIVEN** the pages "Machines" and its child "Laser cutter", both public
- **WHEN** "jdoe" opens `/wiki/laser-cutter`
- **THEN** "Machines" is shown as parent with a link to `/wiki/machines`

#### Scenario: Not readable
- **GIVEN** a page with address `staff-area` for role "Staff"
- **WHEN** "jdoe" without "Staff" opens `/wiki/staff-area`
- **THEN** the "page not found" notice is shown

### Requirement: Page menu
The page view SHALL show beside the content a menu with the tree of pages the viewer may read: top-level pages, each with its child pages below, sorted by title, and for signed-in viewers an entry "Resources" with links to the overview pages. On the overview page of a resource and on the pages that belong to it, the menu SHALL show the tree of that resource instead: its overview page with its readable pages below. The menu SHALL mark the shown page.

#### Scenario: Page tree
- **GIVEN** the pages "Machines" and its child "Laser cutter", both public
- **WHEN** "jdoe" opens `/wiki/machines`
- **THEN** the page menu shows "Laser cutter" below "Machines"

#### Scenario: Page tree of a resource
- **GIVEN** the public page "Laser cutter safety" under the resource "Laser cutter"
- **WHEN** "jdoe" opens `/wiki/laser-cutter-safety`
- **THEN** the page menu shows "Laser cutter safety" below "Laser cutter"

### Requirement: Resource overview page
The page `/wiki/resources/{id}` SHALL show the overview page of the resource (see "Resource overview" in the wiki spec) with the resource name as title, its description, its booking rules and the page menu with the tree of the resource. Holders of "Manage wiki" SHALL be offered "New page", which opens the form with the resource as parent. A visitor who is not signed in SHALL get the sign-in page; an unknown resource SHALL show the "page not found" notice.

#### Scenario: Overview
- **GIVEN** the resource "Laser cutter" with the description "CO2 laser, 60 W" and a slot length of 30 minutes
- **WHEN** "jdoe" opens the overview page of "Laser cutter"
- **THEN** "CO2 laser, 60 W" and the slot length "30 minutes" are shown

#### Scenario: Overview needs sign-in
- **GIVEN** the resource "Laser cutter"
- **WHEN** a visitor who is not signed in opens the overview page of "Laser cutter"
- **THEN** the sign-in page is shown

### Requirement: Export and print
The page view SHALL offer "Download as Markdown" and "Print" to everyone who may read the page. "Print" SHALL print the title, the content and the date of the last change without navigation and actions, so the browser can also save it as PDF. The page `/wiki` SHALL offer "Export wiki", which downloads the export of all pages the viewer may read.

#### Scenario: Download a page
- **GIVEN** a public page "Laser cutter" with address `laser-cutter`
- **WHEN** "jdoe" chooses "Download as Markdown" on `/wiki/laser-cutter`
- **THEN** the file `laser-cutter.md` is downloaded

#### Scenario: Export the wiki
- **GIVEN** a public page
- **WHEN** "jdoe" chooses "Export wiki" on `/wiki`
- **THEN** a ZIP file is downloaded

### Requirement: Edit a page
The form SHALL offer title, address (for new pages filled from the title until the user changes it), parent (a page or a resource), audience with the roles for "Selected roles" and the content with a toolbar for the supported formatting and for links. The toolbar SHALL offer only formatting that is kept when saving. Errors SHALL be shown at the field and nothing SHALL be saved while errors exist. After saving the page SHALL open.

#### Scenario: Save
- **WHEN** an authorized user saves the new public page "Laser cutter safety" with content "Wear goggles"
- **THEN** `/wiki/laser-cutter-safety` shows "Wear goggles"

### Requirement: Version history
The page `/wiki/{address}/history` SHALL list the versions newest first with time and author. Opening a version SHALL show its title and content. Each older version SHALL offer "Restore", which SHALL ask for confirmation.

#### Scenario: History listed
- **GIVEN** the page "Laser cutter" with versions by "admin" and "assistant", "assistant" last
- **WHEN** an authorized user opens `/wiki/laser-cutter/history`
- **THEN** the version by "assistant" is listed first

### Requirement: Localized wiki pages
All fixed texts of the wiki pages SHALL be available in English and German.

#### Scenario: German
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/wiki`
- **THEN** all labels are German
