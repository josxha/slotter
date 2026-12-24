## ADDED Requirements

### Requirement: Overrides in the option form
For each value the option form SHALL offer "Overrides price", "Overrides slot length", "Overrides minimum duration", "Overrides end of booking" and "Only for selected roles", each off by default. The inputs of an attribute SHALL be shown only while it is on. Saving with it off SHALL store the default of resource-options: price 0 added to the resource price per hour, no booking rule, usable by all. An existing value SHALL open with each attribute on that differs from that default.

#### Scenario: New value without overrides
- **WHEN** an authorized user opens `/resource-options/new`
- **THEN** the value shows no price, slot length, minimum duration, end rule or role input

#### Scenario: Override the price
- **GIVEN** the option "Material" with the values "PLA" and "Resin"
- **WHEN** the user turns on "Overrides price" for "Resin", enters 2.00 per hour and saves
- **THEN** the value "Resin" has the price 2.00 per hour adding to the resource price

#### Scenario: Turn an override off
- **GIVEN** the option "Booking type" with the value "Lending" with slot length 1 day
- **WHEN** the user turns off "Overrides slot length" for "Lending" and saves
- **THEN** "Lending" has no slot length

#### Scenario: Existing overrides are on
- **GIVEN** the option "Material" with the value "Resin" restricted to the role "Resin trained"
- **WHEN** the user opens the form of "Material"
- **THEN** "Only for selected roles" is on for "Resin" and shows "Resin trained"

### Requirement: One open value in the option form
The option form SHALL show the inputs of one value at a time. Every other value SHALL show its name and a summary of its overrides (price with unit and mode, booking rules, roles), or "As the resource" without overrides. Opening a value SHALL close the open one. A new or duplicated value SHALL open. After a rejected save the first value with an error SHALL open and other values with errors SHALL be marked.

#### Scenario: Summary of a closed value
- **GIVEN** the option "Material" with the values "PLA" and "Resin" with price 2.00 per hour adding to the resource price
- **WHEN** the user opens the form of "Material"
- **THEN** "Resin" is closed and its summary shows "+€2.00 / hour"

#### Scenario: Open another value
- **GIVEN** the option "Material" with the values "PLA" and "Resin"
- **WHEN** the user opens the form of "Material" and opens "Resin"
- **THEN** the inputs of "Resin" are shown and "PLA" is closed

#### Scenario: Error in a closed value
- **GIVEN** the option "Material" with the values "PLA" and "Resin"
- **WHEN** the user renames "Resin" to "pla", opens "PLA" and saves
- **THEN** the save is rejected
- **AND** "pla" is open with the message that the value name is used twice

### Requirement: Duplicate an option value
Each value in the option form SHALL offer "duplicate". It SHALL add a value directly after it with the same price, price unit, price mode, access and booking rules and the name followed by "(copy)", and open it. Nothing SHALL be saved until the user saves the form.

#### Scenario: Duplicate a value
- **GIVEN** the option "Material" with the value "Resin" with price 2.00 per hour restricted to the role "Resin trained"
- **WHEN** the user duplicates "Resin", renames the copy to "Resin (tough)" and saves
- **THEN** "Material" has the value "Resin (tough)" with price 2.00 per hour restricted to the role "Resin trained"
- **AND** "Resin (tough)" comes directly after "Resin"
- **AND** "Resin" is unchanged

### Requirement: Reorder values in the option form
The option form SHALL let the user move each value one position up or down, and by dragging it to another position. The new order SHALL be saved with the form (see resource-options, "Order of option values").

#### Scenario: Move a value up
- **GIVEN** the option "Material" with the values "PLA" and "Resin"
- **WHEN** the user moves "Resin" up and saves
- **THEN** the values of "Material" are in the order "Resin", "PLA"
