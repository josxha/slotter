## MODIFIED Requirements

### Requirement: Overrides in the resource form
The resource form SHALL offer "Overrides price", "Overrides slot length", "Overrides minimum duration", "Overrides end of booking", "Overrides cancellation deadline", "Overrides booking horizon", "Overrides buffers", "Overrides booking access" and "Overrides opening hours", each off for new resources. While off, the group's value SHALL be shown without input; while on, the inputs SHALL be shown, starting with the group's value.

#### Scenario: New resource shows group values
- **GIVEN** group "3D printing" with default schedule "Lab"
- **WHEN** the user opens `/resources/new` and selects the group "3D printing"
- **THEN** the form shows "Lab" without a schedule input

#### Scenario: Override the opening hours in the form
- **GIVEN** "Prusa MK4" in group "3D printing" with default schedule "Lab"
- **WHEN** the user turns on "Overrides opening hours" for "Prusa MK4", selects the default schedule "Workshop" and saves
- **THEN** "Prusa MK4" uses "Workshop" as default schedule

#### Scenario: Turn an override off in the form
- **GIVEN** "Laser cutter" overrides the price with 6.00 per hour in group "Laser cutting" with price 5.00 per hour
- **WHEN** the user turns off "Overrides price" and saves
- **THEN** "Laser cutter" has the price 5.00 per hour

#### Scenario: Override the booking horizon in the form
- **GIVEN** "Laser cutter" in group "Laser cutting" without booking horizon
- **WHEN** the user turns on "Overrides booking horizon" for "Laser cutter", enters 14 days and saves
- **THEN** "Laser cutter" has the booking horizon 20160 minutes

### Requirement: Group form
An authorized user SHALL create and edit a group in one form with name, description, booking fields and all group booking defaults: price with unit, slot length, minimum duration, end rule, cancellation deadline, booking horizon, buffers, booking access (all or role selection), default schedule and role schedules. Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

#### Scenario: Set the opening hours of a group
- **WHEN** the user opens "3D printing", selects the default schedule "Building" and saves
- **THEN** every resource of "3D printing" without an opening hours override uses "Building"

#### Scenario: Set the booking horizon of a group
- **WHEN** the user opens "3D printing", enters the booking horizon 28 days and saves
- **THEN** the group "3D printing" has the booking horizon 40320 minutes

### Requirement: Durations with unit
The resource form SHALL take the slot length, minimum duration, buffer before, buffer after, cancellation deadline and booking horizon each as a number and a unit in one field. The units SHALL be "minutes", "hours" and "days". A stored value SHALL be shown in the largest unit that divides it without remainder. The rules of each field (see resources) SHALL apply to the value converted to minutes.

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

#### Scenario: Slot length in hours
- **WHEN** the user enters the slot length 2 hours for "Laser cutter" and saves
- **THEN** "Laser cutter" has the slot length 120 minutes

#### Scenario: Borrowed by the day
- **WHEN** the user enters the minimum duration 1 day for "Laser cutter" and saves
- **THEN** "Laser cutter" has the minimum duration 1440 minutes

#### Scenario: Buffer shown in hours
- **GIVEN** "Laser cutter" has the buffer after 60 minutes
- **WHEN** the user opens the form of "Laser cutter"
- **THEN** the buffer after shows 1 hour
