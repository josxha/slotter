# booking-attributes Specification

## Purpose

Instance-specific fields entered with each booking, such as accepting terms of use or how a fee was paid, defined in configuration.

## Requirements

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

### Requirement: Booking attribute values
Every booking SHALL hold one value per defined attribute that was given: for `text` the entered text (at most the maximum length), for `checkbox` checked or not, for `select` one of the choices. A required `text` or `select` SHALL have a value; a required `checkbox` SHALL be checked. Otherwise the booking SHALL be rejected with a message at the field.

#### Scenario: Required checkbox not checked
- **GIVEN** attribute "terms" of type `checkbox`, required
- **WHEN** "jdoe" books without checking it
- **THEN** the booking is rejected with a message at "terms"

#### Scenario: Required select
- **GIVEN** attribute "paid-via" of type `select`, required, with choices "Print account", "Cost center"
- **WHEN** "jdoe" books with "Cost center"
- **THEN** the booking is saved with "paid-via" = "Cost center"

#### Scenario: Value not a choice
- **WHEN** a booking is saved with "paid-via" = "Cash"
- **THEN** the booking is rejected with a message at "paid-via"

### Requirement: Stored attribute values outlive definitions
A booking SHALL store the label (in the booking's language) and the value of each attribute at the time of booking. Changing or removing a definition SHALL NOT change stored bookings.

#### Scenario: Definition removed
- **GIVEN** a booking with "paid-via" = "Cost center"
- **WHEN** the definition "paid-via" is removed and the application restarts
- **THEN** the booking details still show "Paid via: Cost center"

### Requirement: Attribute link
If an attribute has a link URL, the form SHALL show its label as a link to that URL, opened in a new tab.

#### Scenario: Terms of use link
- **GIVEN** attribute "terms" with link `https://example.org/lab-rules`
- **WHEN** the user opens `/book`
- **THEN** the label of the "terms" checkbox links to `https://example.org/lab-rules`
