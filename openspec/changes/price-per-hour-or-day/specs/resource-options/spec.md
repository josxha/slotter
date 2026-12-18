## MODIFIED Requirements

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

### Requirement: Option pages
Users with "Manage resources" SHALL list options sorted by name with their values and the number of resources using them, and create, edit and delete options with their values, prices, price units, price modes and access. The option form SHALL take each value's price as an amount and a unit in one field. All texts SHALL be available in English and German; prices SHALL be shown in the configured currency with their unit (see resource-management-ui, "Prices with unit").

#### Scenario: Edit values
- **WHEN** the user restricts "Resin" to role "Resin trained" and saves
- **THEN** a success message is shown and the list shows "Resin" as restricted

#### Scenario: Day price in the option list
- **GIVEN** the option "Booking type" with the value "Lending" 5.00 per day (replaces)
- **WHEN** an authorized user opens `/resource-options`
- **THEN** "Lending" is shown with "5.00 € / day"
