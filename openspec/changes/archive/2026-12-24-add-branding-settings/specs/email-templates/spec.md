## ADDED Requirements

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

## MODIFIED Requirements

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

### Requirement: Inserted values
Values SHALL be inserted as text: markup in a value SHALL be shown, not interpreted. Line breaks in a value SHALL be kept. The subject SHALL be plain text. `{Logo}` SHALL be inserted as image with the instance name as alternative text, and as the instance name in the plain-text part.

#### Scenario: Name with markup
- **GIVEN** a template body "Hello {RecipientName}"
- **WHEN** an email is sent to a user with first name "<b>Ann</b>"
- **THEN** the body shows "<b>Ann</b>" as text
