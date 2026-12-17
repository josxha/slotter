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
The resource form SHALL offer "New option", which opens the option form without leaving the resource form. Saving the option SHALL assign it to the resource in the form, not required, and keep all values entered in the resource form. Cancelling SHALL change nothing. The resource itself SHALL be saved only with the resource form.

#### Scenario: Create an option while editing
- **WHEN** the user changes the price of "Laser cutter" to 6.00
- **AND** the user creates the option "Material" with the value "Wood" via "New option"
- **THEN** "Material" is assigned in the form and the price still shows 6.00

#### Scenario: Cancel the new option
- **WHEN** the user cancels the option form opened via "New option"
- **THEN** no option is created and the resource form is unchanged
