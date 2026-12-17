## ADDED Requirements

### Requirement: Cancellation deadline with unit
The resource form SHALL take the cancellation deadline as a number and a unit "minutes", "hours" or "days". A stored deadline SHALL be shown in the largest of these units that divides it without remainder. The range of the deadline (see resources, "Cancellation deadline") SHALL apply to the value converted to minutes.

#### Scenario: Two days
- **WHEN** the user enters the cancellation deadline 2 days for "Laser cutter" and saves
- **THEN** "Laser cutter" has the cancellation deadline 2880 minutes

#### Scenario: Shown in days
- **GIVEN** "Laser cutter" has the cancellation deadline 1440 minutes
- **WHEN** the user opens the form of "Laser cutter"
- **THEN** the cancellation deadline shows 1 day

#### Scenario: Shown in minutes
- **GIVEN** "Laser cutter" has the cancellation deadline 90 minutes
- **WHEN** the user opens the form of "Laser cutter"
- **THEN** the cancellation deadline shows 90 minutes

#### Scenario: Too long
- **WHEN** the user enters the cancellation deadline 366 days for "Laser cutter" and saves
- **THEN** an error is shown at the cancellation deadline

### Requirement: New option from the resource form
The resource form SHALL offer "New option", which adds an option with a name and one or more value names directly in the resource form, without another form. The values SHALL get the defaults of "Option value data" and be usable by all. The option SHALL be created and assigned, not required, only in the same save as the resource; the rules of "Option data" and "Option value data" (see resource-options) SHALL apply.

#### Scenario: Create an option while editing
- **WHEN** the user changes the price of "Laser cutter" to 6.00
- **AND** the user adds the new option "Material" with the value "Wood" and saves
- **THEN** the option "Material" exists with the value "Wood" and price 0
- **AND** "Laser cutter" has "Material" assigned and the price 6.00

#### Scenario: Leave without saving
- **WHEN** the user adds the new option "Material" with the value "Wood"
- **AND** the user leaves the resource form without saving
- **THEN** no option "Material" exists

#### Scenario: Option name already used
- **GIVEN** the option "Material" exists
- **WHEN** the user adds the new option "material" with the value "Wood" and saves
- **THEN** the save is rejected with a message at the new option
- **AND** "Laser cutter" is unchanged
