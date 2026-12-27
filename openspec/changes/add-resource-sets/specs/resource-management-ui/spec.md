## MODIFIED Requirements

### Requirement: Resource list
The resource page SHALL list all resources sorted by group name, then by name, with name, group, price with unit, number of instances, default schedule and booking access ("all" or the role names). A device SHALL be listed below its set with its set instead of price, instances, schedule and access. The list SHALL be filterable by group.

#### Scenario: List resources
- **GIVEN** "Laser cutter" (group "Laser cutting", 5.00, 1, "Lab", role "Laser"), the set "Prusa MK4" (group "3D printing", 1.00, 4 devices, "Lab", all) and "Coffee machine" (group "Other")
- **WHEN** an authorized user opens `/resources`
- **THEN** the order is "Prusa MK4" with its devices, "Laser cutter", "Coffee machine" with these values

#### Scenario: Filter by group
- **WHEN** the user filters by "3D printing"
- **THEN** only resources of "3D printing" are listed

### Requirement: Resource form
An authorized user SHALL create and edit a resource in one form with name, description, kind (single resource, set or device of a set), group (required), the overrides (see "Overrides in the resource form") and assigned options with their "required" flag. For a device the form SHALL show only name, description and its set. For a set the form SHALL list its devices with links and offer to add a device. Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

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

#### Scenario: Add a device to a set
- **GIVEN** the set "Prusa MK4" with 2 devices
- **WHEN** the user opens the form of "Prusa MK4", adds the device "Prusa MK4 Back" and saves it
- **THEN** "Prusa MK4" lists 3 devices and has 3 instances

#### Scenario: Device form
- **GIVEN** the device "Prusa MK4 Left" of the set "Prusa MK4"
- **WHEN** the user opens the form of "Prusa MK4 Left"
- **THEN** only name, description and the set "Prusa MK4" are shown
