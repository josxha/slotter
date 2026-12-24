## MODIFIED Requirements

### Requirement: Booking rules in the option form
The option form SHALL take slot length and minimum duration of each value as a number with a unit "minutes", "hours" or "days", and the end rule, each only while the value overrides it (see resource-management-ui, "Overrides in the option form"). The option list SHALL show the booking rules a value sets. All texts SHALL be available in English and German.

#### Scenario: Booking rules in the list
- **GIVEN** the option "Booking type" with the value "Lending" with slot length 1 day
- **WHEN** an authorized user opens `/resource-options`
- **THEN** "Lending" is shown with the slot length "1 day"

## ADDED Requirements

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
