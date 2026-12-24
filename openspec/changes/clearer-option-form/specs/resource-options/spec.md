## MODIFIED Requirements

### Requirement: Booking rules in the option form
The option form SHALL take slot length and minimum duration of each value as a number with a unit "minutes", "hours" or "days", and the end rule, each only while the value overrides it (see resource-management-ui, "Overrides in the option form"). The option list SHALL show the booking rules a value sets. All texts SHALL be available in English and German.

#### Scenario: Booking rules in the list
- **GIVEN** the option "Booking type" with the value "Lending" with slot length 1 day
- **WHEN** an authorized user opens `/resource-options`
- **THEN** "Lending" is shown with the slot length "1 day"
