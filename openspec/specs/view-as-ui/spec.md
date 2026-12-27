# view-as-ui Specification

## Purpose

How users start and end a view as roles or as a user and see that a view is active.

## Requirements

### Requirement: Start a view from the roles page
For users with "View as roles", the roles page SHALL offer "View as". It SHALL let the user select one or more roles and offer only roles the user may view as (see `view-as`); `Signed-in users` SHALL NOT be offered because every view holds it.

#### Scenario: Entry hidden without permission
- **GIVEN** a user who holds every permission but not "View as roles"
- **WHEN** the user opens `/roles`
- **THEN** it has no "View as" button

#### Scenario: Only allowed roles offered
- **GIVEN** "jdoe" holds only "View as roles", "Manage role members" and "View bookings"
- **AND** role "Staff" holds "Manage opening hours" and role "Readers" holds "View bookings"
- **WHEN** "jdoe" chooses "View as" on `/roles`
- **THEN** "Readers" is offered and "Staff" is not

#### Scenario: Start a view as two roles
- **GIVEN** an administrator
- **WHEN** the administrator selects roles "A" and "B" in "View as" on `/roles` and confirms
- **THEN** the home page is shown in the view as "A" and "B"

### Requirement: Start a view from the user form
The user form SHALL offer "View as this user" to users with "View as users" for accounts they may view as.

#### Scenario: Action in the user form
- **GIVEN** an administrator
- **WHEN** the administrator opens account "anna" and chooses "View as this user"
- **THEN** the home page is shown in the view as "anna"

### Requirement: View banner
While a view is active, every page SHALL show at its top a banner that stays visible while scrolling and is clearly distinct from status messages. It SHALL show "Viewing as" with the viewed user's name or the selected role names and "End view". "End view" SHALL return to the open page with the viewer's own permissions. The user menu SHALL show "Viewing as" and the viewed name too.

#### Scenario: Banner in a view as user
- **GIVEN** an administrator views Slotter as Anna Smith
- **WHEN** the administrator opens `/bookings`
- **THEN** the banner shows "Viewing as Anna Smith" and "End view"
- **AND** the user menu shows "Viewing as Anna Smith"

#### Scenario: End the view
- **GIVEN** an administrator views Slotter as role "Student assistant" on `/calendar`
- **WHEN** the administrator chooses "End view"
- **THEN** `/calendar` is shown without the banner

### Requirement: Messages after a view ends
When a view ended because it was no longer allowed, the next page SHALL show a status message naming the reason.

#### Scenario: Viewed account deactivated
- **GIVEN** an administrator views Slotter as "anna"
- **WHEN** the account "anna" is deactivated and the administrator then opens `/`
- **THEN** the status message says that the view has ended because it is no longer allowed

### Requirement: Localized view
All texts of "View as", the banner and the messages SHALL be available in English and German.

#### Scenario: German banner
- **GIVEN** the UI language is German
- **AND** an administrator views Slotter as role "Student assistant"
- **WHEN** the administrator opens `/`
- **THEN** all labels are German
