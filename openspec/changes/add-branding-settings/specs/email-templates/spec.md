## ADDED Requirements

### Requirement: Branding placeholders
Every template SHALL also offer `{InstanceName}` (the setting `App:Name`) and `{Logo}` (the logo of the page header, see app-layout: the configured logo, else the Slotter logo). `{Logo}` SHALL be allowed only in the body; in the subject, saving SHALL fail with an error naming `{Logo}`. The default templates SHALL NOT contain `{Logo}`.

#### Scenario: Instance name in the subject
- **GIVEN** `App:Name` is "Lab booking"
- **AND** the English "Booking reminder" subject is "{InstanceName}: reminder"
- **WHEN** the reminder of a booking of "jdoe" is sent
- **THEN** the email has the subject "Lab booking: reminder"

#### Scenario: Logo in the body
- **GIVEN** the setting `App:Logo` is a PNG file
- **AND** the English "Invitation" body starts with `{Logo}`
- **WHEN** an administrator invites "anna@example.org"
- **THEN** the invitation email shows the configured logo at the start of the body

#### Scenario: Logo in the subject
- **WHEN** a user saves the "Booking reminder" template with subject "{Logo} Reminder"
- **THEN** nothing is saved and the error names `{Logo}`

## MODIFIED Requirements

### Requirement: Inserted values
Values SHALL be inserted as text: markup in a value SHALL be shown, not interpreted. Line breaks in a value SHALL be kept. The subject SHALL be plain text. `{Logo}` SHALL be inserted as image with the instance name as alternative text, and as the instance name in the plain-text part.

#### Scenario: Name with markup
- **GIVEN** a template body "Hello {RecipientName}"
- **WHEN** an email is sent to a user with first name "<b>Ann</b>"
- **THEN** the body shows "<b>Ann</b>" as text
