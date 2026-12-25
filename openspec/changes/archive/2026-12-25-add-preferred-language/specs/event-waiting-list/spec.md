## MODIFIED Requirements

### Requirement: Waiting-list emails
The user SHALL get an email when joining (name, period, position, link to the event page), when promoted (like the registration confirmation, stating that a place became free), when the entry ends and when removed (with reason). The responsible user SHALL get the notice of a new registration when a user is promoted. Emails SHALL use the recipient's language (see account-language), for users without one the stored language of the entry. A failed delivery SHALL NOT undo the operation.

#### Scenario: Confirmation of joining
- **WHEN** "jdoe" joins the waiting list of "Laser cutter introduction"
- **THEN** "jdoe" receives an email with position 1

#### Scenario: Promotion in the language of the entry
- **GIVEN** "jdoe" has no preferred language
- **AND** "jdoe" joined the waiting list with German UI
- **WHEN** a participant cancels their registration with English UI
- **THEN** the email to "jdoe" is German
