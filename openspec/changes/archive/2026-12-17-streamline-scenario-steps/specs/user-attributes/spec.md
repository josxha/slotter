## MODIFIED Requirements

### Requirement: Attribute definitions
Operators SHALL define attributes in configuration with key, label, optional labels per language, required flag, editable-by-user flag and maximum length. Keys SHALL be unique and match `^[a-z][a-z0-9-]{0,63}$`. Invalid definitions SHALL stop the start with an error naming the attribute.

#### Scenario: Duplicate key
- **GIVEN** two definitions with key "student-number"
- **WHEN** the application starts
- **THEN** the start fails with an error naming "student-number"

#### Scenario: Localized label
- **GIVEN** attribute "student-number" with label "Student number" and German label "Matrikelnummer"
- **AND** the UI language is German
- **WHEN** the user opens `/account/manage`
- **THEN** the field is labeled "Matrikelnummer"

### Requirement: Editing by the user
A user SHALL edit the own values of attributes marked editable by the user on the profile page, unless the value comes from a directory source. Other attributes SHALL be shown read-only. Required attributes SHALL be required when editable. The change SHALL be recorded as "account changed" with the user as actor.

#### Scenario: Not editable by user
- **GIVEN** attribute "student-number" is not editable by the user
- **WHEN** "ben" opens `/account/manage`
- **THEN** the student number is shown read-only
