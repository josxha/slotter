## MODIFIED Requirements

### Requirement: Booking field pages
Users with "Manage resources" SHALL list fields sorted by name with label, type, phase and the groups and resources using them, and create, edit, copy and delete fields. Copying SHALL keep the label and append "(copy)" to the name. All texts SHALL be available in English and German.

#### Scenario: List shows usage
- **GIVEN** "Paid by" is assigned to "3D printing" and "Wood shop"
- **WHEN** an authorized user opens `/booking-fields`
- **THEN** "Paid by" is listed with "3D printing" and "Wood shop"

#### Scenario: Copy a field
- **GIVEN** the field "Paid by" with the label "Paid by"
- **WHEN** the user copies "Paid by" and saves
- **THEN** the field "Paid by (copy)" exists with the label "Paid by" and the same type and choices

### Requirement: Log field changes
The system SHALL record an event in the event log with acting user and field name when a field is created, changed or deleted.

#### Scenario: Log creation
- **WHEN** a user creates the field "Paid by"
- **THEN** the event log contains an entry naming the user and "Paid by"

## ADDED Requirements

### Requirement: Field name
A field SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively). The name SHALL be shown only in administration (field list, resource and group forms, deletion messages, event log, statistics); the label SHALL be shown to users.

#### Scenario: Two fields with the same label
- **GIVEN** the field "Purpose (3D printing)" with the label "Purpose"
- **WHEN** an authorized user saves the field "Purpose (wood shop)" with the label "Purpose"
- **THEN** the field "Purpose (wood shop)" exists with the label "Purpose"

#### Scenario: Name already used
- **GIVEN** the field "Paid by"
- **WHEN** an authorized user saves another field with the name "paid by"
- **THEN** the save is rejected with the message that the name is already used

### Requirement: Names of existing fields
On update, each existing field SHALL get its label as name, trimmed and cut to 100 characters. Where this name is already used, the field SHALL get the name followed by " (2)", " (3)" and so on, in the order the fields were created.

#### Scenario: Two fields with the same label
- **GIVEN** before the update, the fields "Purpose" of "3D printing" and "Purpose" of "Wood shop" were created in this order and differ
- **WHEN** Slotter is updated
- **THEN** the fields are named "Purpose" and "Purpose (2)", both with the label "Purpose"
