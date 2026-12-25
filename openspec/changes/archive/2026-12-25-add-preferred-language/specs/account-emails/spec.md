## MODIFIED Requirements

### Requirement: Account email templates
Each account email SHALL have a subject, text and an action link label in English and German. The email SHALL be rendered in the recipient's language (see account-language, "Email language"). Values inserted into the HTML body (names, links) SHALL be HTML-encoded. The HTML body SHALL contain the action as a link; the plain-text body SHALL contain the full URL.

#### Scenario: German confirmation
- **GIVEN** the UI language is German
- **WHEN** a user registers
- **THEN** the confirmation email has a German subject and text

#### Scenario: Password reset in the preferred language
- **GIVEN** "jdoe" has the preferred language English
- **AND** the UI language is German
- **WHEN** a password reset is requested for "jdoe"
- **THEN** the password reset email to "jdoe" is English

#### Scenario: Name with markup
- **WHEN** an invitation is sent to a user with first name "<b>Ann</b>"
- **THEN** the HTML body shows the name as text, not as markup
