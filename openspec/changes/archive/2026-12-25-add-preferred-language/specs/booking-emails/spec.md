## MODIFIED Requirements

### Requirement: Booking email language and links
Booking emails SHALL be rendered in the recipient's language (see account-language, "Email language"). A booking SHALL store the UI language of the request that created it, used for recipients without a preferred language, falling back to English. Links SHALL use the instance URL `App:PublicUrl`. Values inserted into the HTML body SHALL be HTML-encoded.

#### Scenario: German booking
- **GIVEN** "jdoe" has no preferred language
- **AND** "jdoe" books with German UI
- **WHEN** the confirmation and later the reminder are sent
- **THEN** both are in German

#### Scenario: Preferred language wins
- **GIVEN** "jdoe" has the preferred language English
- **AND** "jdoe" books with German UI
- **WHEN** the reminder is sent
- **THEN** the reminder is English
