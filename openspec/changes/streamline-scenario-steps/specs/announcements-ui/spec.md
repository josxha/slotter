## MODIFIED Requirements

### Requirement: Manage announcements permission
The permission catalog SHALL contain "Manage announcements" in the category "System". Only signed-in users holding it SHALL access `/announcements`, `/announcements/new` and `/announcements/{id}`. The administration navigation SHALL show "Announcements" to them.

#### Scenario: Without permission
- **GIVEN** a user who holds every permission but not "Manage announcements"
- **WHEN** the user opens `/announcements`
- **THEN** the access denied page is shown

### Requirement: Announcements on the home page
The home page SHALL show the announcements that apply to the viewer, also to visitors who are not signed in, in the order of the announcements capability, each with title, text with line breaks, the "New" mark and the first day. Without announcements no announcement section SHALL be shown.

#### Scenario: Shown with line breaks
- **GIVEN** an announcement for everyone with text "Line 1" and "Line 2" on two lines
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the announcement is shown with both lines

### Requirement: Localized announcement pages
All texts of the announcement pages and the home page section SHALL be available in English and German.

#### Scenario: German
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/announcements`
- **THEN** the page title is "Ankündigungen"
