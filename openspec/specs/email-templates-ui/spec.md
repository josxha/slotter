# email-templates-ui Specification

## Purpose

Pages to list, edit, preview and reset email templates, with their permission and navigation entry.

## Requirements

### Requirement: Manage email templates permission
The permission catalog SHALL contain "Manage email templates" in the category "System". Only signed-in users holding it SHALL access `/email-templates` and `/email-templates/{type}`. The administration navigation SHALL show "Email templates" to them.

#### Scenario: Without permission
- **GIVEN** a user who holds every permission but not "Manage email templates"
- **WHEN** the user opens `/email-templates`
- **THEN** the access denied page is shown

### Requirement: List email templates
The page `/email-templates` SHALL list every email type, grouped by accounts, bookings, events and announcements, with its name, a short description of when it is sent, and per language whether it is default or customized. Each row SHALL open `/email-templates/{type}` (type in kebab-case, e.g. `booking-confirmation`).

#### Scenario: Customized marked
- **GIVEN** the German "Booking confirmation" template is customized
- **WHEN** an authorized user opens `/email-templates`
- **THEN** "Booking confirmation" shows German as customized and English as default

### Requirement: Edit a template
The page `/email-templates/{type}` SHALL offer the language, the subject, the body as formatted text and the action label, filled with the customized or else the default template. The UI language SHALL be preselected. Switching the language with unsaved changes SHALL ask for confirmation. Errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

#### Scenario: Default prefilled
- **GIVEN** the English "Booking reminder" template is not customized
- **WHEN** an authorized user opens `/email-templates/booking-reminder`
- **THEN** the subject field contains "Reminder: booking {Interval}"

#### Scenario: Save
- **WHEN** an authorized user changes the subject of `/email-templates/booking-reminder` to "See you soon" and saves
- **THEN** the page shows a success message and the language is marked as customized

### Requirement: Placeholder list
The edit page SHALL list the placeholders of the template with their description and mark required ones. Choosing a placeholder SHALL insert it at the cursor of the subject or body, whichever was focused last.

#### Scenario: Insert placeholder
- **GIVEN** an authorized user opens `/email-templates/booking-confirmation`
- **WHEN** the user places the cursor at the end of the body and chooses `{Interval}`
- **THEN** the body ends with `{Interval}`

### Requirement: Template preview
The edit page SHALL show a preview of subject, body and action link of the current, unsaved input, filled with example values for every placeholder.

#### Scenario: Preview with example values
- **GIVEN** an authorized user opens `/email-templates/booking-confirmation`
- **WHEN** the user types "Hello {RecipientName}" as body
- **THEN** the preview shows "Hello" followed by an example name

### Requirement: Reset from the page
For a customized template the edit page SHALL offer "Reset to default", which asks for confirmation, removes the customization and shows the default. For a default template it SHALL NOT be offered.

#### Scenario: Reset offered
- **GIVEN** the English "Invitation" template is customized
- **WHEN** an authorized user opens `/email-templates/invitation` and resets it
- **THEN** the form shows the default English subject and the language is marked as default

### Requirement: Email delivery disabled hint
When email delivery is disabled, both pages SHALL show that no emails are sent; editing SHALL remain possible.

#### Scenario: Disabled
- **GIVEN** `Email:Enabled` is false
- **WHEN** an authorized user opens `/email-templates`
- **THEN** a hint states that email delivery is disabled

### Requirement: Localized email template pages
All texts of the email template pages, including email type names, descriptions and placeholder descriptions, SHALL be available in English and German.

#### Scenario: German
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/email-templates`
- **THEN** all labels are German
