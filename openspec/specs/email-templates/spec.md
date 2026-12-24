# email-templates Specification

## Purpose

Lets operators adapt the subject, body and action label of every email Slotter sends, per email type and language, with placeholders for the values of each email.

## Requirements

### Requirement: Templates per email type and language
Every email type SHALL have one template per supported language (English, German). A template SHALL consist of a subject, a body and the label of the action link. A template SHALL be either the default shipped with Slotter or customized. An email SHALL be rendered from the customized template of its type and language if one exists, else from the default.

#### Scenario: Customized template used
- **GIVEN** the German template of "Booking confirmation" is customized with subject "Ihre Buchung {Interval}"
- **WHEN** "jdoe" books with German UI
- **THEN** the confirmation email has the subject "Ihre Buchung" followed by the interval

#### Scenario: Other language keeps the default
- **GIVEN** only the German template of "Booking confirmation" is customized
- **WHEN** "jdoe" books with English UI
- **THEN** the confirmation email has the default English subject

### Requirement: Body formatting
The body SHALL support paragraphs, line breaks, headings, bold, italic, underline, strikethrough, bulleted and numbered lists, quotes and links with `http`, `https` or `mailto` targets. Any other markup, attributes and link targets SHALL be removed when a template is saved; its text SHALL be kept.

#### Scenario: Script removed
- **WHEN** a template body containing a script element and a bold "Welcome" is saved
- **THEN** the stored body contains the bold "Welcome" and no script

#### Scenario: Unsafe link target removed
- **WHEN** a template body with a link to `javascript:alert(1)` and text "Click" is saved
- **THEN** the stored body contains the text "Click" without a link

### Requirement: Common placeholders
Every template SHALL offer `{RecipientName}` (display name of the recipient, else the user name, else the address) and `{ProductName}` (the instance name, setting `App:Name`). Placeholders SHALL be allowed in subject and body. Each placeholder SHALL have a localized description.

#### Scenario: Recipient name
- **GIVEN** a template body "Hello {RecipientName}"
- **WHEN** the email is sent to "Anna Smith"
- **THEN** the body reads "Hello Anna Smith"

#### Scenario: Instance name
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** a visitor registers "anna@example.org" with a valid password
- **THEN** the confirmation email to "anna@example.org" has the subject "Confirm your email address for Lab booking"

### Requirement: Placeholders of account emails
The templates "Confirm email address", "Password reset", "Invitation" and "Registration attempt" SHALL also offer `{UserName}`. "Password reset code" SHALL also offer `{Code}`, which is required.

#### Scenario: Reset code required
- **WHEN** a user saves the "Password reset code" template without `{Code}`
- **THEN** nothing is saved and the error names `{Code}`

### Requirement: Placeholders of booking emails
The templates "Booking confirmation", "Booking reminder", "Booking changed" and "Booking cancelled" SHALL also offer `{Interval}` and `{Details}` (resource, options, price, note, booking fields and acting user, one per line).

#### Scenario: Details placeholder
- **GIVEN** the "Booking confirmation" body contains `{Details}`
- **WHEN** "jdoe" books "Laser cutter"
- **THEN** the email lists "Laser cutter" where `{Details}` was

### Requirement: Placeholders of event emails
The templates of event and event registration emails SHALL also offer `{EventName}`, `{Interval}` and `{Details}`. The template "Announcement" SHALL also offer `{Title}`, `{Text}` and `{Visible}` (visibility period).

#### Scenario: Event name
- **GIVEN** the "Event assigned" subject is "New event: {EventName}"
- **WHEN** "admin" assigns event "Workshop" to "assistant"
- **THEN** "assistant" receives an email with subject "New event: Workshop"

### Requirement: Placeholder validation
Saving SHALL fail with an error naming the placeholder if subject or body contains a placeholder the template does not offer or lacks a required one. Text in braces that is not a placeholder name (e.g. with spaces) SHALL be kept as text.

#### Scenario: Unknown placeholder
- **WHEN** a user saves the "Booking reminder" template with body "Hi {Code}"
- **THEN** nothing is saved and the error names `{Code}`

### Requirement: Inserted values
Values SHALL be inserted as text: markup in a value SHALL be shown, not interpreted. Line breaks in a value SHALL be kept. The subject SHALL be plain text. `{Logo}` SHALL be inserted as image with the instance name as alternative text, and as the instance name in the plain-text part.

#### Scenario: Name with markup
- **GIVEN** a template body "Hello {RecipientName}"
- **WHEN** an email is sent to a user with first name "<b>Ann</b>"
- **THEN** the body shows "<b>Ann</b>" as text

### Requirement: Action link
Every email with an action SHALL show the action link after the body with the label of the template, and the full URL below it. The link SHALL NOT be editable in the template.

#### Scenario: Custom label
- **GIVEN** the action label of "Booking confirmation" is "Open my booking"
- **WHEN** "jdoe" books
- **THEN** the email contains a link "Open my booking" to the booking details page

### Requirement: Plain-text part
The plain-text part of every email SHALL be derived from the rendered body: paragraphs and headings separated by blank lines, list items on their own lines, links followed by their URL, followed by the action label and URL.

#### Scenario: Link in plain text
- **GIVEN** a template body with a link "house rules" to `https://example.org/rules`
- **WHEN** the email is sent
- **THEN** the plain-text part contains "house rules (https://example.org/rules)"

### Requirement: Reset to default
A customized template SHALL be resettable to the default. After a reset, emails SHALL use the default again, also the defaults of later Slotter versions.

#### Scenario: Reset
- **GIVEN** the English "Booking reminder" template is customized
- **WHEN** a user resets it
- **THEN** the next reminder uses the default English text

### Requirement: Template events
Saving a template SHALL record the event "Email template changed" and resetting it "Email template reset", each with the email type and language.

#### Scenario: Change recorded
- **WHEN** "admin" saves the German "Invitation" template
- **THEN** the event log contains "Email template changed" with "Invitation" and "German"

### Requirement: Logo placeholder
Every template SHALL also offer `{Logo}`: the logo of the page header (see app-layout), that is the configured logo, else the Slotter logo. `{Logo}` SHALL be allowed only in the body; in the subject, saving SHALL fail with an error naming `{Logo}`. The default templates SHALL NOT contain `{Logo}`.

#### Scenario: Logo in the body
- **GIVEN** the setting `App:Logo` is a PNG file
- **AND** the English "Invitation" body starts with `{Logo}`
- **WHEN** an administrator invites "anna@example.org"
- **THEN** the invitation email shows the configured logo at the start of the body

#### Scenario: Logo in the subject
- **WHEN** a user saves the "Booking reminder" template with subject "{Logo} Reminder"
- **THEN** nothing is saved and the error names `{Logo}`
