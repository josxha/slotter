# resource-management-ui Specification

## Purpose

Defines the pages to manage resources, their access control and navigation entry.

## Requirements

### Requirement: Permission for resource pages
The permission catalog SHALL contain "Manage resources". Only signed-in users holding it SHALL access the resource pages (`/resources`), group pages (`/resource-groups`), option pages (`/resource-options`) and booking field pages (`/booking-fields`), each with `/new` and `/{id}`. Anonymous visitors SHALL be redirected to sign-in.

#### Scenario: Unauthorized user
- **GIVEN** a user who holds every permission but not "Manage resources"
- **WHEN** the user opens `/resources`, `/resource-groups`, `/resource-options` or `/booking-fields`
- **THEN** the access denied page is shown

#### Scenario: Anonymous visitor
- **WHEN** a visitor who is not signed in opens `/resources`
- **THEN** the sign-in page is shown

### Requirement: Navigation entry
The administration navigation SHALL show "Resources", "Resource groups", "Options" and "Booking fields" to users with "Manage resources".

#### Scenario: Without permission
- **GIVEN** a user who holds only "Manage roles"
- **WHEN** the user opens any page
- **THEN** the administration navigation shows "Roles" and none of the resource entries

### Requirement: Resource list
The resource page SHALL list all resources sorted by group name, then by name, with name, group, price with unit, number of instances, default schedule and booking access ("all" or the role names). Members SHALL NOT be rows of their own: a set SHALL be collapsed and SHALL expand to list its members below it, with links to their forms, also when the list is sorted. The list SHALL be filterable by group.

#### Scenario: List resources
- **GIVEN** "Laser cutter" (group "Laser cutting", 5.00, 1, "Lab", role "Laser"), the set "Prusa MK4" (group "3D printing", 1.00, 4 members, "Lab", all) and "Coffee machine" (group "Other")
- **WHEN** an authorized user opens `/resources`
- **THEN** the order is "Prusa MK4", "Laser cutter", "Coffee machine" with these values

#### Scenario: Expand a set
- **GIVEN** the set "Prusa MK4" with 2 members
- **WHEN** the user expands "Prusa MK4" in the list
- **THEN** "Prusa MK4 1" and "Prusa MK4 2" are listed below "Prusa MK4"

#### Scenario: Filter by group
- **WHEN** the user filters by "3D printing"
- **THEN** only resources of "3D printing" are listed

### Requirement: Delete a resource from the UI
Deleting a resource SHALL require confirming a dialog that names the resource, the number of its bookings that will be deleted or lose the resource, and that users of upcoming bookings are notified by email.

#### Scenario: Cancel deletion
- **WHEN** the user clicks delete on "Laser cutter" and cancels the dialog
- **THEN** "Laser cutter" still exists

#### Scenario: Dialog names bookings
- **GIVEN** "Laser cutter" has 3 bookings
- **WHEN** the user clicks delete on "Laser cutter"
- **THEN** the dialog states that 3 bookings will be deleted

### Requirement: Localized resource pages
All texts of the resource pages SHALL be available in English and German; prices SHALL be shown in the configured currency with the culture's number format.

#### Scenario: German UI
- **GIVEN** the UI language is German
- **AND** the setting `App:Currency` is `EUR`
- **WHEN** an authorized user opens `/resources`
- **THEN** all labels are German
- **AND** 1.5 is shown as "1,50 €"

#### Scenario: Configured currency
- **GIVEN** the setting `App:Currency` is `CHF`
- **AND** the UI language is German
- **WHEN** an authorized user opens `/resources`
- **THEN** 1.5 is shown as "1,50 CHF" and no amount is converted

### Requirement: Resource form
An authorized user SHALL create and edit a resource in one form with name, description, kind, group (required), the overrides (see "Overrides in the resource form") and assigned options with their "required" flag. See "Members in the resource form" for kinds and members. Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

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

### Requirement: Copy a resource
The resource list SHALL offer "copy" for every resource. It SHALL open the new resource form filled with all settings of that resource, including group, options, access roles and role schedules, and the name followed by "(copy)". Nothing SHALL be saved until the user saves the form.

#### Scenario: Second machine of the same kind
- **GIVEN** a resource "Laser cutter" with the option "Material" and the access role "Laser"
- **WHEN** the user chooses "copy", renames it to "Laser cutter 2" and saves
- **THEN** "Laser cutter 2" exists with the option "Material" and the access role "Laser", and "Laser cutter" is unchanged

### Requirement: Sort and search the resource list
The resource list SHALL be sortable by name, group, price, instances, default schedule or booking access, ascending or descending. Sorting by price SHALL compare prices per hour, counting a price per day as a 24th of it. A search field SHALL filter it by name, group and default schedule, case-insensitive. Without a sorted column the order of "Resource list" applies.

#### Scenario: Sort and search
- **GIVEN** resources "Laser cutter", "Prusa MK4" and "Coffee machine"
- **WHEN** the user sorts by name descending and searches "c"
- **THEN** the order is "Laser cutter", "Coffee machine"

#### Scenario: No match
- **WHEN** the user searches "xyz"
- **THEN** the list says that no entries match the search or filters

#### Scenario: Sort by price with different units
- **GIVEN** "Laser cutter" with price 5.00, "Prusa MK4" with price 1.00 and "Sewing machine" with price 20.00 per day
- **WHEN** the user sorts by price ascending
- **THEN** the order is "Sewing machine", "Prusa MK4", "Laser cutter"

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

### Requirement: Booking fields in resource and group forms
The resource form and the group form SHALL offer a list of assigned booking fields, each chosen from the field list by its name with a flag "required" (not offered for checklists), showing its label, type and phase. Fields SHALL be added, removed and reordered like event registration questions.

#### Scenario: Add a field to a resource
- **GIVEN** the text field "Cost centre" asked when booking exists
- **WHEN** the user assigns the field "Cost centre" as required to "Laser cutter" and saves
- **THEN** booking "Laser cutter" asks for "Cost centre"

#### Scenario: Choose between fields with the same label
- **GIVEN** the fields "Purpose (3D printing)" and "Purpose (wood shop)" both with the label "Purpose"
- **WHEN** the user opens the field choice in the form of "Laser cutter"
- **THEN** both fields are offered by their names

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

### Requirement: Overrides in the option form
For each value the option form SHALL offer "Overrides price", "Overrides slot length", "Overrides minimum duration", "Overrides end of booking" and "Only for selected roles", each off by default. The inputs of an attribute SHALL be shown only while it is on. Saving with it off SHALL store the default of resource-options: price 0 added to the resource price per hour, no booking rule, usable by all. An existing value SHALL open with each attribute on that differs from that default.

#### Scenario: New value without overrides
- **WHEN** an authorized user opens `/resource-options/new`
- **THEN** the value shows no price, slot length, minimum duration, end rule or role input

#### Scenario: Override the price
- **GIVEN** the option "Material" with the values "PLA" and "Resin"
- **WHEN** the user turns on "Overrides price" for "Resin", enters 2.00 per hour and saves
- **THEN** the value "Resin" has the price 2.00 per hour adding to the resource price

#### Scenario: Turn an override off
- **GIVEN** the option "Booking type" with the value "Lending" with slot length 1 day
- **WHEN** the user turns off "Overrides slot length" for "Lending" and saves
- **THEN** "Lending" has no slot length

#### Scenario: Existing overrides are on
- **GIVEN** the option "Material" with the value "Resin" restricted to the role "Resin trained"
- **WHEN** the user opens the form of "Material"
- **THEN** "Only for selected roles" is on for "Resin" and shows "Resin trained"

### Requirement: One open value in the option form
The option form SHALL show the inputs of one value at a time. Every other value SHALL show its name and a summary of its overrides (price with unit and mode, booking rules, roles), or "As the resource" without overrides. Opening a value SHALL close the open one. A new or duplicated value SHALL open. After a rejected save the first value with an error SHALL open and other values with errors SHALL be marked.

#### Scenario: Summary of a closed value
- **GIVEN** the option "Material" with the values "PLA" and "Resin" with price 2.00 per hour adding to the resource price
- **WHEN** the user opens the form of "Material"
- **THEN** "Resin" is closed and its summary shows "+€2.00 / hour"

#### Scenario: Open another value
- **GIVEN** the option "Material" with the values "PLA" and "Resin"
- **WHEN** the user opens the form of "Material" and opens "Resin"
- **THEN** the inputs of "Resin" are shown and "PLA" is closed

#### Scenario: Error in a closed value
- **GIVEN** the option "Material" with the values "PLA" and "Resin"
- **WHEN** the user renames "Resin" to "pla", opens "PLA" and saves
- **THEN** the save is rejected
- **AND** "pla" is open with the message that the value name is used twice

### Requirement: Duplicate an option value
Each value in the option form SHALL offer "duplicate". It SHALL add a value directly after it with the same price, price unit, price mode, access and booking rules and the name followed by "(copy)", and open it. Nothing SHALL be saved until the user saves the form.

#### Scenario: Duplicate a value
- **GIVEN** the option "Material" with the value "Resin" with price 2.00 per hour restricted to the role "Resin trained"
- **WHEN** the user duplicates "Resin", renames the copy to "Resin (tough)" and saves
- **THEN** "Material" has the value "Resin (tough)" with price 2.00 per hour restricted to the role "Resin trained"
- **AND** "Resin (tough)" comes directly after "Resin"
- **AND** "Resin" is unchanged

### Requirement: Reorder values in the option form
The option form SHALL let the user move each value one position up or down, and by dragging it to another position. The new order SHALL be saved with the form (see resource-options, "Order of option values").

#### Scenario: Move a value up
- **GIVEN** the option "Material" with the values "PLA" and "Resin"
- **WHEN** the user moves "Resin" up and saves
- **THEN** the values of "Material" are in the order "Resin", "PLA"

### Requirement: New booking field from the resource and group forms
The resource form and the group form SHALL offer "New booking field", which adds a field with all field data directly in the form. The field SHALL be created in the field list and assigned only in the same save as the resource or group; the rules of booking-fields, "Field definitions", SHALL apply.

#### Scenario: Create a field while editing a group
- **WHEN** the user adds the new select field "Paid by" with the choices "Internal team" and "Invoice" to group "Wood shop" and saves
- **THEN** the field "Paid by" exists in the field list
- **AND** "Wood shop" has "Paid by" assigned

#### Scenario: Leave the group form without saving
- **WHEN** the user adds the new field "Paid by" to group "Wood shop"
- **AND** the user leaves the group form without saving
- **THEN** no field "Paid by" exists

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

### Requirement: Members in the resource form
The kind SHALL be "single resource" or "set"; an existing resource SHALL also offer "member of a set", so it can join or leave a set. For a member the form SHALL show only name, description and its set. For a saved set the form SHALL list its members with links and SHALL add a new member from a name and a description; new members SHALL be created only there. Before a set is saved it SHALL offer no members.

#### Scenario: Add a member to a set
- **GIVEN** the set "Prusa MK4" with 2 members
- **WHEN** the user opens the form of "Prusa MK4" and adds the member "Prusa MK4 Back"
- **THEN** "Prusa MK4" lists 3 members and has 3 instances

#### Scenario: No member kind for a new resource
- **WHEN** the user opens the form for a new resource
- **THEN** the kind offers only "single resource" and "set"

#### Scenario: Member form
- **GIVEN** the member "Prusa MK4 Left" of the set "Prusa MK4"
- **WHEN** the user opens the form of "Prusa MK4 Left"
- **THEN** only name, description and the set "Prusa MK4" are shown
