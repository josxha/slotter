## MODIFIED Requirements

### Requirement: Booking attribute definitions
Operators SHALL define booking attributes in configuration (`Bookings:Attributes`) with key, label, optional labels per language, type (`text`, `checkbox` or `select`), required flag, optional link URL and, depending on the type, maximum length (`text`) or choices (`select`). Keys SHALL be unique and match `^[a-z][a-z0-9-]{0,63}$`. A `select` SHALL have at least one choice. Invalid definitions SHALL stop the start with an error naming the attribute.

#### Scenario: Select without choices
- **GIVEN** attribute "paid-via" of type `select` without choices
- **WHEN** the application starts
- **THEN** the start fails with an error naming "paid-via"

#### Scenario: Localized label
- **GIVEN** attribute "terms" with label "I accept the terms of use" and German label "Ich akzeptiere die Nutzungsbedingungen"
- **AND** the UI language is German
- **WHEN** the user opens `/book`
- **THEN** the checkbox is labeled "Ich akzeptiere die Nutzungsbedingungen"

### Requirement: Attribute link
If an attribute has a link URL, the form SHALL show its label as a link to that URL, opened in a new tab.

#### Scenario: Terms of use link
- **GIVEN** attribute "terms" with link `https://example.org/lab-rules`
- **WHEN** the user opens `/book`
- **THEN** the label of the "terms" checkbox links to `https://example.org/lab-rules`
