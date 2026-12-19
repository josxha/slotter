## ADDED Requirements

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
The option form SHALL take slot length and minimum duration of each value as a number with a unit "minutes", "hours" or "days" (empty = as the resource) and the end rule with the choice "as the resource". The option list SHALL show the booking rules a value sets. All texts SHALL be available in English and German.

#### Scenario: Booking rules in the list
- **GIVEN** the option "Booking type" with the value "Lending" with slot length 1 day
- **WHEN** an authorized user opens `/resource-options`
- **THEN** "Lending" is shown with the slot length "1 day"
