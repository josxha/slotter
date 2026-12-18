## ADDED Requirements

### Requirement: Option with booking rules on the booking page
If the selected resource has an option with booking rules (see resource-options), the page SHALL ask for its value directly after the resource and before the duration, with the values the user may use; if the option is not required, the page SHALL also offer "none" (rules of the resource). The option SHALL NOT be asked again after the start time. Choosing another value SHALL reset the duration and the later steps.

#### Scenario: Booking type before the duration
- **GIVEN** "Sewing machine" with the option "Booking type" with the values "On site" and "Lending"
- **WHEN** "jdoe" selects "Sewing machine" on `/book`
- **THEN** the page asks for "Booking type" before the duration

#### Scenario: Day steps for lending
- **GIVEN** the same resource with slot length 1 hour and "Lending" with slot length 1 day
- **WHEN** "jdoe" selects "Sewing machine" and "Lending"
- **THEN** only durations of whole days are accepted

#### Scenario: Lending starts at a start time of the resource
- **GIVEN** the same resource, "Lab" open Monday to Friday 12:00–18:00 and "Lending" with end rule "end in a later opening window"
- **WHEN** "jdoe" selects "Sewing machine", "Lending", 1 day and Monday
- **THEN** the start times are 12:00, 13:00, 14:00, 15:00, 16:00 and 17:00

#### Scenario: Preselected interval with booking type
- **GIVEN** "Sewing machine" is free Monday 14:00 to Tuesday 14:00 for "jdoe"
- **WHEN** "jdoe" opens `/book?resource=7&start=2026-03-02T14:00&end=2026-03-03T14:00`
- **AND** "jdoe" selects "Lending"
- **THEN** the details step for "Sewing machine", Monday 14:00 to Tuesday 14:00 is shown

### Requirement: Option with booking rules for any of a group
For "any" of a group, the page SHALL ask for the option with booking rules before the duration only if every resource of the group has this option. Otherwise the page SHALL NOT offer values with booking rules for "any" of the group.

#### Scenario: All sewing machines lend
- **GIVEN** "Sewing machine 1" and "Sewing machine 2" in "Sewing" both have "Booking type"
- **WHEN** "jdoe" selects "any" of "Sewing"
- **THEN** the page asks for "Booking type" before the duration

#### Scenario: Group with mixed options
- **GIVEN** "Sewing machine 1" has "Booking type" and "Sewing machine 2" has no option
- **WHEN** "jdoe" selects "any" of "Sewing"
- **THEN** the page asks for the duration without asking for "Booking type"

### Requirement: Duration in days
If the duration step is a whole number of days, the page SHALL ask for the duration in days; otherwise in hours.

#### Scenario: Duration in days
- **GIVEN** "Sewing machine" with "Lending" with slot length 1 day
- **WHEN** "jdoe" selects "Sewing machine" and "Lending"
- **THEN** the page asks for the duration in days

## MODIFIED Requirements

### Requirement: Booking form fields
After the resource, the page SHALL ask for the duration in steps of the slot grid, at least the minimum duration (both of the selected value with booking rules, if any, otherwise of the resource; for "any" of a group: the common slot grid and the shortest minimum duration of its resources). After the start time, it SHALL show a selection per other assigned option with the values the user may use, a note and "send reminder", on by default.

#### Scenario: Required option
- **GIVEN** "Prusa MK4" with required option "Material"
- **WHEN** the user selects "Prusa MK4" and a start time
- **THEN** the page shows a required selection "Material" with the values the user may use

#### Scenario: Time choices follow the slot grid
- **GIVEN** "Prusa MK4" with slot length 30 is selected
- **WHEN** the user opens the start times (booking page) or the start selection (edit form)
- **THEN** only times every 30 minutes are offered

#### Scenario: Duration steps
- **GIVEN** "any" of "3D printing" is selected, with "Prusa MK4" (slot length 30) and "Prusa XL" (slot length 15)
- **WHEN** the user enters the duration
- **THEN** only multiples of 30 minutes are accepted
