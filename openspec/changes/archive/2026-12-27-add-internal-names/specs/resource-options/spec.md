## MODIFIED Requirements

### Requirement: Option data
An option SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively), an optional display name (at most 100 characters after trimming, not unique), an optional description (at most 2000 characters) and at least one value. The name SHALL be the internal name, shown only in administration.

#### Scenario: Create an option
- **WHEN** an authorized user saves the option "Material" with values "PLA" and "rPLA"
- **THEN** the option "Material" exists with both values

#### Scenario: Option without values
- **WHEN** an option is saved without a value
- **THEN** the save is rejected with a message at the values

#### Scenario: Two options with the same display name
- **GIVEN** the option "Material" without display name
- **WHEN** an authorized user saves the option "Material (no TPU)" with the display name "Material"
- **THEN** the option "Material (no TPU)" exists with the display name "Material"

### Requirement: Log option changes
The system SHALL record an event in the event log with acting user and option name (the internal name) when an option is created, changed or deleted.

#### Scenario: Log change
- **WHEN** a user adds the value "PETG" to "Material"
- **THEN** the event log contains an entry naming the user and "Material"

### Requirement: Option pages
Users with "Manage resources" SHALL list options sorted by name with their display name, their values and the number of resources using them, and create, edit and delete options with their values, prices, price units, price modes and access. The option form SHALL take each value's price as an amount and a unit in one field. All texts SHALL be available in English and German; prices SHALL be shown in the configured currency with their unit (see app-layout, "Prices with unit").

#### Scenario: Edit values
- **WHEN** the user restricts "Resin" to role "Resin trained" and saves
- **THEN** a success message is shown and the list shows "Resin" as restricted

#### Scenario: Day price in the option list
- **GIVEN** the option "Booking type" with the value "Lending" 5.00 per day (replaces)
- **WHEN** an authorized user opens `/resource-options`
- **THEN** "Lending" is shown with "€5.00 / day"

#### Scenario: Display name in the option list
- **GIVEN** the option "Material (no TPU)" with the display name "Material"
- **WHEN** an authorized user opens `/resource-options`
- **THEN** "Material (no TPU)" is listed with the display name "Material"

### Requirement: Copy an option
The option list SHALL offer "copy" for every option. It SHALL open the new option form filled with the display name (the option's name if it has none), the description and all values with their prices, price modes and roles, and the name followed by "(copy)". Nothing SHALL be saved until the user saves the form.

#### Scenario: Similar material list
- **GIVEN** an option "Material" with the values "Acrylic" and "Wood"
- **WHEN** the user chooses "copy", renames it to "Material (large)" and saves
- **THEN** "Material (large)" exists with the values "Acrylic" and "Wood", and "Material" is unchanged

#### Scenario: Copy keeps the display name
- **GIVEN** an option "Material" with the display name "Filament"
- **WHEN** the user chooses "copy" and saves
- **THEN** "Material (copy)" exists with the display name "Filament"

#### Scenario: Copy of an option without display name
- **GIVEN** an option "Material" without display name
- **WHEN** the user chooses "copy" and saves
- **THEN** "Material (copy)" exists with the display name "Material"

## ADDED Requirements

### Requirement: Shown option name
Wherever users book or see bookings (booking page, booking details, booking history, emails, calendar feed, exports outside statistics), an option SHALL be shown by its display name, else by its name. Administration pages (option list, resource and group forms, deletion messages, event log) SHALL show the name. A booking SHALL store the shown name with its option values.

#### Scenario: Booking page shows the display name
- **GIVEN** "Prusa MK4" uses the option "Material (no TPU)" with the display name "Material"
- **WHEN** "jdoe" selects "Prusa MK4" on the booking page
- **THEN** the option is shown as "Material"

#### Scenario: Option without display name
- **GIVEN** "Prusa MK4" uses the option "Nozzle" without display name
- **WHEN** "jdoe" selects "Prusa MK4" on the booking page
- **THEN** the option is shown as "Nozzle"

#### Scenario: Stored name
- **GIVEN** a booking of "Prusa MK4" with "Material" = "PLA", where the option "Material (no TPU)" had the display name "Material"
- **WHEN** the display name is changed to "Filament"
- **THEN** the booking details still show "Material: PLA"

### Requirement: One shown name per resource
A resource SHALL NOT be saved with two assigned options that are shown with the same name (see "Shown option name") in any supported language, compared case-insensitively after trimming.

#### Scenario: Two options shown as "Material"
- **GIVEN** the options "Material" and "Material (no TPU)" with the display name "Material"
- **WHEN** a resource is saved with both options
- **THEN** the save is rejected with the message that two options are shown as "Material"
