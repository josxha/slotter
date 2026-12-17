# user-attributes Specification

## Purpose

Instance-specific text attributes on accounts, such as a student number: definition, values, who edits them and directory sources.

## Requirements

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

### Requirement: Attribute values
An account SHALL hold at most one text value per defined attribute, not longer than its maximum length. An empty value SHALL remove the stored value. Values of attributes no longer defined SHALL be kept but not shown. Values SHALL be deleted with the account.

#### Scenario: Too long
- **GIVEN** attribute "student-number" with maximum length 10
- **WHEN** a value with 11 characters is saved
- **THEN** the save is rejected with an error at the field

#### Scenario: Definition removed and restored
- **GIVEN** "ben" has value "12345" for "student-number"
- **WHEN** the definition is removed and later added again
- **THEN** the value is hidden while undefined and shown again afterwards

### Requirement: Editing by user managers
Holders of "Manage users" SHALL edit every attribute of an account in the user form unless the value comes from a directory source. Required attributes SHALL be required in this form.

#### Scenario: Set student number
- **WHEN** an administrator sets "student-number" of "ben" to "12345"
- **THEN** "ben" has the value and an "account changed" event lists "attr:student-number"

### Requirement: Editing by the user
A user SHALL edit the own values of attributes marked editable by the user on the profile page, unless the value comes from a directory source. Other attributes SHALL be shown read-only. Required attributes SHALL be required when editable. The change SHALL be recorded as "account changed" with the user as actor.

#### Scenario: Not editable by user
- **GIVEN** attribute "student-number" is not editable by the user
- **WHEN** "ben" opens `/account/manage`
- **THEN** the student number is shown read-only

### Requirement: Attributes at registration
Self-registration SHALL show attributes editable by the user. Required ones SHALL be required. Without attribute definitions, registration SHALL show no attribute inputs and work as before.

#### Scenario: Required at registration
- **GIVEN** attribute "department" is required and editable by the user
- **WHEN** a person registers without a department
- **THEN** registration is rejected with an error at the department field

#### Scenario: No attributes configured
- **GIVEN** no attributes are defined
- **WHEN** a person registers with email and password
- **THEN** the account is created and no attribute inputs are shown

### Requirement: Directory sources
A sign-in method with a directory (LDAP, external provider) SHALL map attributes to directory fields. On every sign-in mapped values SHALL be overwritten from the directory; an empty directory value SHALL remove the stored value. Mapped values SHALL be read-only in every form for accounts of that sign-in method. A mapping to an undefined attribute SHALL stop the start with an error.

#### Scenario: LDAP student number
- **GIVEN** LDAP maps "student-number" to directory attribute "employeeNumber"
- **WHEN** "jdoe" signs in with LDAP and the directory has "employeeNumber" = "4711"
- **THEN** "jdoe" has "student-number" = "4711" and the field is read-only in the user form and on the profile page

### Requirement: Search and personal data
The user list search SHALL match attribute values. The personal data download SHALL contain all stored values with their keys.

#### Scenario: Find by student number
- **GIVEN** "ben" has "student-number" = "12345"
- **WHEN** a user manager searches "12345"
- **THEN** "ben" is listed
