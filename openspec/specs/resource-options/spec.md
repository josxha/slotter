# resource-options Specification

## Purpose

Defines reusable options with values (e.g. "Material" with "PLA"), their prices and role access, their assignment to resources, deletion, logging and management pages.

## Requirements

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

### Requirement: Option value data
A value SHALL have a name (required, at most 100 characters, unique within its option case-insensitively), a price (at most 2 decimals, default 0) with the price unit "per hour" (default) or "per day", and a price mode "adds to resource price" (default) or "replaces resource price". The price SHALL be ≥ 0 for "replaces resource price"; for "adds to resource price" it MAY be negative (a discount).

#### Scenario: Duplicate value
- **WHEN** "Material" is saved with values "PLA" and "pla"
- **THEN** the save is rejected with the message that the value name is used twice

#### Scenario: Discount
- **WHEN** a value "Member" with mode "adds" and price per hour -0.50 is saved
- **THEN** the value is saved with -0.50

#### Scenario: Negative price
- **WHEN** a value with mode "replaces" is saved with price per hour -1
- **THEN** the save is rejected with a message at the price

#### Scenario: Value with a day price
- **WHEN** a value "Lending" with mode "replaces" and price per day 5.00 is saved
- **THEN** the value is saved with 5.00 per day

### Requirement: Option value access
A value SHALL be usable by all users with access to the resource, or only by holders of at least one selected role. Holders of `Administrator` SHALL always be allowed to use every value. Saving a value restricted to roles without any role SHALL be rejected.

#### Scenario: Restricted value
- **GIVEN** the value "Resin" of "Material" is restricted to role "Resin trained"
- **WHEN** usage is checked for a user without "Resin trained"
- **THEN** the result is "no permission for this option value"

#### Scenario: Unrestricted value
- **GIVEN** the value "PLA" is usable by all
- **WHEN** usage is checked for a user with access to the resource
- **THEN** the user may use "PLA"

### Requirement: Assign options to resources
A resource SHALL have zero or more assigned options, each at most once and each with a flag "required". An option SHALL be assignable to any number of resources. A value's price and access SHALL be the same on every resource.

#### Scenario: Reuse an option
- **WHEN** "Prusa MK4" and "Bambu X1" are both saved with option "Material"
- **THEN** both offer the values of "Material" with the same prices

#### Scenario: Option assigned twice
- **WHEN** a resource is saved with "Material" assigned twice
- **THEN** the save is rejected with the message that the option is used twice

### Requirement: At most one option with replacing prices per resource
A resource SHALL NOT be saved with two assigned options that both contain a value with price mode "replaces resource price".

#### Scenario: Two replacing options
- **GIVEN** options "Material" and "Service level" each contain a replacing value
- **WHEN** a resource is saved with both
- **THEN** the save is rejected with a message at the options

### Requirement: Delete options and values
An authorized user SHALL delete an option after confirmation. Deleting SHALL be rejected while a resource uses the option; the rejection SHALL name the resources. Removing a value from an option SHALL be allowed.

#### Scenario: Option in use
- **GIVEN** "Prusa MK4" uses "Material"
- **WHEN** the user deletes "Material"
- **THEN** the deletion is rejected with the message that "Prusa MK4" uses it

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

### Requirement: Booking rules of option values
A value MAY set a slot length, a minimum duration and an end rule (see resources, "Booking end relative to opening hours"); each is empty by default, meaning "as the resource". A set slot length SHALL be between 5 minutes and 1 day and divide 1440 without remainder. A set minimum duration SHALL be a multiple of the value's slot length, or of the resource's if the value sets none. An option with at least one such value is an option with booking rules.

#### Scenario: Lending value
- **WHEN** an authorized user saves the option "Booking type" with the value "On site" and the value "Lending" with slot length 1 day and end rule "end in a later opening window"
- **THEN** "Lending" has slot length 1440 minutes and end rule "end in a later opening window"
- **AND** "On site" has no booking rules

#### Scenario: Invalid value slot length
- **WHEN** an option is saved with a value with slot length 25 minutes
- **THEN** the save is rejected with a message at the slot length of the value

#### Scenario: Value minimum not a multiple
- **WHEN** an option is saved with a value with slot length 1 day and minimum duration 36 hours
- **THEN** the save is rejected with a message at the minimum duration of the value

### Requirement: Booking rules in the option form
The option form SHALL take slot length and minimum duration of each value as a number with a unit "minutes", "hours" or "days", and the end rule, each only while the value overrides it (see resource-management-ui, "Overrides in the option form"). The option list SHALL show the booking rules a value sets. All texts SHALL be available in English and German.

#### Scenario: Booking rules in the list
- **GIVEN** the option "Booking type" with the value "Lending" with slot length 1 day
- **WHEN** an authorized user opens `/resource-options`
- **THEN** "Lending" is shown with the slot length "1 day"

### Requirement: Order of option values
The values of an option SHALL have an order, set in the option form. The option form, the option list and the value choice when booking SHALL show the values in this order. A new value SHALL come last unless it is a duplicate (see resource-management-ui, "Duplicate an option value"). Copying an option SHALL keep the order. Existing values SHALL keep the order in which they were created.

#### Scenario: Values in the saved order
- **GIVEN** the option "Material" with the values "PLA", "PETG" and "Resin"
- **WHEN** an authorized user moves "Resin" to the first position and saves
- **THEN** the values of "Material" are in the order "Resin", "PLA", "PETG"

#### Scenario: Order when booking
- **GIVEN** the option "Material" with the values in the order "Resin", "PLA"
- **AND** "Prusa MK4" uses the option "Material"
- **WHEN** "jdoe" chooses the value of "Material" when booking "Prusa MK4"
- **THEN** the values are offered in the order "Resin", "PLA"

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
