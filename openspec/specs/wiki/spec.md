# wiki Specification

## Purpose

Wiki: pages with address, parent page or resource, audience, sanitized content, search, versions, resource overview pages and export as Markdown.

## Requirements

### Requirement: Page data
A wiki page SHALL have a title (required, at most 200 characters after trimming, unique ignoring case), an address, formatted content (at most 200,000 characters), an optional parent page or resource, and an audience.

#### Scenario: Missing title
- **WHEN** a user saves a page without title
- **THEN** the save is rejected with the message that the title is required

#### Scenario: Duplicate title
- **GIVEN** a page "Laser cutter safety"
- **WHEN** a user saves another page titled "laser cutter safety"
- **THEN** the save is rejected with the message that the title is already in use

### Requirement: Page address
The address SHALL consist of lowercase letters, digits and single hyphens, 1–100 characters, start and end with a letter or digit, be unique and not be `new`, `resources` or `index` (the file name of the index in the wiki export). A new page SHALL get its address from the title unless the user enters one. Changing the title SHALL keep the address. The address MAY be changed when editing; the old address SHALL then lead to the "page not found" notice like an unknown address.

#### Scenario: Address from the title
- **WHEN** a user creates the page "Laser cutter: Safety rules" without address
- **THEN** the page has the address `laser-cutter-safety-rules`

#### Scenario: Invalid address
- **WHEN** a user creates a page with the address `Laser Cutter`
- **THEN** the save is rejected with a message at the address

#### Scenario: Reserved address
- **WHEN** a user creates a page with the address `new`
- **THEN** the save is rejected with a message at the address

#### Scenario: Address kept after renaming
- **GIVEN** the page "Laser cutter" with address `laser-cutter`
- **WHEN** a user renames it to "Laser cutter Trotec"
- **THEN** the page still has the address `laser-cutter`

#### Scenario: Address changed
- **GIVEN** the page "Laser cutter" with address `laser-cutter`
- **WHEN** a user changes its address to `trotec`
- **THEN** the page has the address `trotec`
- **AND** no page has the address `laser-cutter`

### Requirement: Content formatting
Content SHALL support paragraphs, line breaks, headings, bold, italic, underline, strikethrough, bulleted and numbered lists, quotes, tables and links. Link targets SHALL be `http`, `https` or `mailto` URLs or paths on the same instance starting with a single `/`. Any other markup, attributes and link targets SHALL be removed when a page is saved; their text SHALL be kept.

#### Scenario: Script removed
- **WHEN** a page whose content contains a script element and a bold "Wear goggles" is saved
- **THEN** the stored content contains the bold "Wear goggles" and no script

#### Scenario: Link to another page kept
- **WHEN** a page with a link to `/wiki/laser-cutter` and text "Laser cutter" is saved
- **THEN** the stored content links "Laser cutter" to `/wiki/laser-cutter`

#### Scenario: Unsafe link target removed
- **WHEN** a page with a link to `javascript:alert(1)` and text "Click" is saved
- **THEN** the stored content contains the text "Click" without a link

#### Scenario: Image removed
- **WHEN** a page with an image of `https://example.org/a.png` is saved
- **THEN** the stored content contains no image

### Requirement: Page hierarchy
A page MAY have a parent page. A page SHALL NOT be its own parent or the parent of one of its ancestors. A page without parent page MAY belong to a resource instead; it is then a subpage of the resource's overview page (see "Resource overview"). Other pages without parent SHALL be top-level pages. Deleting a resource SHALL make its pages top-level pages.

#### Scenario: Cycle rejected
- **GIVEN** the page "Machines" is the parent of "Laser cutter"
- **WHEN** a user sets "Laser cutter" as parent of "Machines"
- **THEN** the save is rejected with a message at the parent page

#### Scenario: Resource deleted
- **GIVEN** the public page "Laser cutter safety" under the resource "Laser cutter"
- **WHEN** the resource "Laser cutter" is deleted
- **THEN** "Laser cutter safety" is a top-level page

### Requirement: Page audience
The audience SHALL be one of "Public" (also visitors who are not signed in), "All signed-in users" or "Selected roles"; with "Selected roles" at least one role SHALL be chosen. A user SHALL be able to read a page when its audience includes the user and its parent page, if any, is readable. Holders of "Manage wiki" SHALL read every page.

#### Scenario: Role page hidden
- **GIVEN** a page for role "Staff"
- **WHEN** "jdoe" without "Staff" searches for its title
- **THEN** the page is not found

#### Scenario: Child of a restricted page
- **GIVEN** a page "Staff area" for role "Staff" with the public child page "Opening checklist"
- **WHEN** a visitor who is not signed in opens the address of "Opening checklist"
- **THEN** the sign-in page is shown

### Requirement: Deleted roles in audiences
Deleting a role SHALL remove it from page audiences; a page without remaining roles SHALL be readable only by holders of "Manage wiki".

#### Scenario: Last role deleted
- **GIVEN** a page only for role "Staff"
- **WHEN** role "Staff" is deleted
- **THEN** "jdoe" cannot read the page

### Requirement: Search pages
A search SHALL find the pages the user may read whose title or text contains the search term, ignoring case and markup. Pages with the term in the title SHALL come first, then by title.

#### Scenario: Found by content
- **GIVEN** a public page "Laser cutter" whose content contains "Wear goggles"
- **WHEN** "jdoe" searches for "goggles"
- **THEN** the result is "Laser cutter"

#### Scenario: Markup not searched
- **GIVEN** a public page "Rules" whose content contains only a paragraph "Be careful"
- **WHEN** "jdoe" searches for "strong"
- **THEN** no page is found

### Requirement: Page versions
Each save that creates a page or changes its title or content SHALL keep a version with title, content, author and time. Versions SHALL be kept until the page is deleted.

#### Scenario: Version on change
- **GIVEN** the page "Laser cutter" with one version
- **WHEN** "admin" changes its content
- **THEN** the page has two versions and the newest has the author "admin"

#### Scenario: No version without content change
- **GIVEN** the page "Laser cutter" with one version
- **WHEN** "admin" changes only its audience
- **THEN** the page has one version

### Requirement: Restore a version
Restoring an older version SHALL set the page's title and content to those of the version and keep this as a new version by the restoring user. The restore SHALL be rejected when the version's title is now used by another page.

#### Scenario: Restore
- **GIVEN** the page "Laser cutter" whose first version contains "Wear goggles" and whose current content does not
- **WHEN** "admin" restores the first version
- **THEN** the current content contains "Wear goggles"
- **AND** the newest version has the author "admin"

### Requirement: Concurrent changes
Saving a page SHALL be rejected with the message that the page was changed in the meantime when it was saved or restored by someone else after the user opened it.

#### Scenario: Changed in the meantime
- **GIVEN** "admin" and "assistant" open the page "Laser cutter" for editing
- **AND** "assistant" saves it
- **WHEN** "admin" saves it
- **THEN** the save is rejected with the message that the page was changed in the meantime

### Requirement: Resource overview
Each resource SHALL have an overview page built from the resource: its name, its description and its booking rules (group, price, slot length, minimum duration, booking horizon, cancellation deadline, buffer times and who may book), and the pages that belong to it. For a resource, its pages a user may read SHALL be offered as a tree, sorted by title.

#### Scenario: Pages of a resource
- **GIVEN** the public page "Laser cutter safety" and the page "Laser cutter maintenance" for role "Staff", both under the resource "Laser cutter"
- **WHEN** "jdoe" without "Staff" asks for the pages of "Laser cutter"
- **THEN** only "Laser cutter safety" is offered

### Requirement: Readability of resource pages
Signed-in users SHALL read every overview page; visitors who are not signed in SHALL NOT. A page that belongs to a resource, directly or through its parent pages, SHALL be readable only by signed-in users, in addition to its audience.

#### Scenario: Resource page needs sign-in
- **GIVEN** the public page "Laser cutter safety" under the resource "Laser cutter"
- **WHEN** a visitor who is not signed in opens the address of "Laser cutter safety"
- **THEN** the sign-in page is shown

### Requirement: Export a page as Markdown
Exporting a page SHALL produce a Markdown file named `<address>.md` that starts with the title as top-level heading, followed by the content with its headings, emphasis, strikethrough, lists, quotes, tables and links. Underlined text SHALL be kept as plain text. Links to wiki pages SHALL become absolute links on the instance URL `App:PublicUrl`.

#### Scenario: Page as Markdown
- **GIVEN** a public page "Laser cutter" with address `laser-cutter` whose content contains a bold "Wear goggles"
- **WHEN** "jdoe" exports "Laser cutter" as Markdown
- **THEN** the file `laser-cutter.md` starts with "# Laser cutter" and contains "**Wear goggles**"

### Requirement: Export the wiki
Exporting the wiki SHALL produce a ZIP file with one Markdown file per page the user may read, as for a single page, and an `index.md` listing these pages as a tree with links to their files; pages of a resource SHALL be listed below the resource name. Links to exported pages SHALL point to their files; links to other wiki pages SHALL be absolute links on the instance URL.

#### Scenario: Only readable pages
- **GIVEN** the public page "Laser cutter" and the page "Staff area" for role "Staff"
- **WHEN** "jdoe" without "Staff" exports the wiki
- **THEN** the ZIP file contains `index.md` and `laser-cutter.md` and no file for "Staff area"

#### Scenario: Links between exported pages
- **GIVEN** the public pages "Machines" and "Laser cutter", "Machines" links to `/wiki/laser-cutter`
- **WHEN** "jdoe" exports the wiki
- **THEN** `machines.md` links to `laser-cutter.md`

### Requirement: Delete a page
Deleting a page SHALL delete its versions. Deleting a page that has child pages SHALL be rejected with a message naming the number of child pages. Links to the page in other pages SHALL stay and lead to a "page not found" notice.

#### Scenario: Page with children
- **GIVEN** the page "Machines" with the child page "Laser cutter"
- **WHEN** a user deletes "Machines"
- **THEN** the deletion is rejected with the message that the page has 1 child page

### Requirement: Authors of deleted accounts
When an account is deleted, its versions SHALL stay and show "deleted user" as author.

#### Scenario: Author deleted
- **GIVEN** a version of "Laser cutter" by "assistant"
- **WHEN** the account "assistant" is deleted
- **THEN** the version shows the author "deleted user"

### Requirement: Log page changes
Creating, changing, restoring and deleting a page SHALL be recorded in the event log with the title.

#### Scenario: Created
- **WHEN** an authorized user creates the page "Laser cutter safety"
- **THEN** the event log contains "Wiki page created" with "Laser cutter safety"

#### Scenario: Restored
- **GIVEN** the page "Laser cutter" with two versions
- **WHEN** an authorized user restores the first version
- **THEN** the event log contains "Wiki page restored" with "Laser cutter"
