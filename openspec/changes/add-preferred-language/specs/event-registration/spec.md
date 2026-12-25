## MODIFIED Requirements

### Requirement: Registration email language and links
Registration emails SHALL be rendered in the recipient's language (see account-language, "Email language"). For participants without a preferred language, the confirmation and the reminder SHALL use the stored language of the registration, falling back to English. Links SHALL use `App:PublicUrl`.

#### Scenario: German participant
- **GIVEN** "jdoe" has no preferred language
- **AND** "jdoe" registered with German UI
- **WHEN** the reminder is sent
- **THEN** the reminder is German

#### Scenario: Notice in the language of the responsible user
- **GIVEN** "assistant" is responsible for "Laser cutter introduction" and has the preferred language English
- **AND** the UI language is German
- **WHEN** "jdoe" registers
- **THEN** the notice to "assistant" is English
