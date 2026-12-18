# announcements-ui Specification

## Purpose

Pages to manage announcements, their permission and navigation entry, and their display on the home page.

## Requirements

### Requirement: Manage announcements permission
The permission catalog SHALL contain "Manage announcements" in the category "System". Only signed-in users holding it SHALL access `/announcements`, `/announcements/new` and `/announcements/{id}`. The administration navigation SHALL show "Announcements" to them.

#### Scenario: Without permission
- **GIVEN** a user who holds every permission but not "Manage announcements"
- **WHEN** the user opens `/announcements`
- **THEN** the access denied page is shown

### Requirement: List announcements
The page `/announcements` SHALL list all announcements, including not yet visible and expired ones, with title, audience, visibility period and pin, sorted as on the home page. Each row SHALL offer edit, copy and delete; delete SHALL ask for confirmation.

#### Scenario: Expired listed
- **GIVEN** an announcement visible until yesterday
- **WHEN** an authorized user opens `/announcements`
- **THEN** the announcement is listed as expired

### Requirement: Edit an announcement
The form SHALL offer title, text, first and last day, pin and audience; with "Selected roles" it SHALL offer the roles. Errors SHALL be shown at the field and nothing SHALL be saved while errors exist. After saving the list SHALL open. Copy SHALL open the form with all values and the title with "(copy)", unsaved.

#### Scenario: Save
- **WHEN** an authorized user saves "Closed on Friday" for everyone
- **THEN** the list shows "Closed on Friday" with audience "Everyone"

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

### Requirement: Email options in the form
The form for a new announcement SHALL offer "Send by email" if email delivery is enabled, off by default, and with it "Only users active in the last N days" with the number of days. The form of an existing announcement SHALL NOT offer sending and SHALL show whether and when it was sent by email.

#### Scenario: Options for a new announcement
- **WHEN** an authorized user opens `/announcements/new`
- **THEN** "Send by email" is offered and off

#### Scenario: Sent announcement
- **GIVEN** an announcement that was sent by email
- **WHEN** an authorized user opens it
- **THEN** "Send by email" is not offered and the time of sending is shown
