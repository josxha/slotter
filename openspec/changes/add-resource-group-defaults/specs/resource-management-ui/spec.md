## MODIFIED Requirements

### Requirement: Resource list
The resource page SHALL list all resources sorted by group name, then by name, with name, group, price with unit, number of instances, default schedule and booking access ("all" or the role names). Values a resource overrides SHALL be marked. The list SHALL be filterable by group.

#### Scenario: List resources
- **GIVEN** "Laser cutter" (group "Laser cutting", 5.00, 1, "Lab", role "Laser"), "Prusa MK4" (group "3D printing", 1.00, 4, "Lab", all) and "Coffee machine" (group "Other")
- **WHEN** an authorized user opens `/resources`
- **THEN** the order is "Prusa MK4", "Laser cutter", "Coffee machine" with these values

#### Scenario: Filter by group
- **WHEN** the user filters by "3D printing"
- **THEN** only resources of "3D printing" are listed

### Requirement: Resource form
An authorized user SHALL create and edit a resource in one form with name, description, instances, group (required), the overrides (see "Overrides in the resource form") and assigned options with their "required" flag. Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

#### Scenario: Edit a resource
- **WHEN** the user changes the price of "Laser cutter" to 6.00 and saves
- **THEN** a success message is shown and the list shows 6.00

#### Scenario: Validation error
- **WHEN** the user saves a resource with slot length 25
- **THEN** an error is shown at the slot length and the entered values remain

#### Scenario: Assign an option
- **WHEN** the user assigns "Material" as required to "Prusa MK4" and saves
- **THEN** "Prusa MK4" uses "Material" as required option

#### Scenario: Disable self-cancellation
- **WHEN** the user clears the cancellation deadline of "Laser cutter" and saves
- **THEN** users can no longer cancel their own bookings of "Laser cutter"

### Requirement: Price with unit in the resource form
The resource form and the group form SHALL take the price as an amount and a unit "per hour" or "per day" in one field. A new group SHALL start with "per hour". The rules of the price (see resources, "Resource data") SHALL apply to the amount.

#### Scenario: Enter a day price
- **WHEN** the user enters the price 20.00 per day for "Sewing machine" and saves
- **THEN** "Sewing machine" has the price 20.00 per day

#### Scenario: Day price shown in the form
- **GIVEN** "Sewing machine" has the price 20.00 per day
- **WHEN** the user opens the form of "Sewing machine"
- **THEN** the price shows 20.00 per day

#### Scenario: New resource
- **GIVEN** group "3D printing" with price 1.00 per hour
- **WHEN** the user opens `/resources/new` and selects the group "3D printing"
- **THEN** the price shows 1.00 per hour

#### Scenario: New group
- **WHEN** the user opens `/resource-groups/new`
- **THEN** the price shows 0.00 per hour

## ADDED Requirements

### Requirement: Overrides in the resource form
The resource form SHALL offer "Overrides price", "Overrides slot length", "Overrides minimum duration", "Overrides end of booking", "Overrides cancellation deadline", "Overrides buffers", "Overrides booking access" and "Overrides opening hours", each off for new resources. While off, the group's value SHALL be shown without input; while on, the inputs SHALL be shown, starting with the group's value.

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

### Requirement: Group form
An authorized user SHALL create and edit a group in one form with name, description, booking fields and all group booking defaults: price with unit, slot length, minimum duration, end rule, cancellation deadline, buffers, booking access (all or role selection), default schedule and role schedules. Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

#### Scenario: Set the opening hours of a group
- **WHEN** the user opens "3D printing", selects the default schedule "Building" and saves
- **THEN** every resource of "3D printing" without an opening hours override uses "Building"
