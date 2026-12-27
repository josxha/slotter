# booking-fields Specification

## Purpose

Fields defined once in a central list and assigned to resource groups and resources, filled in when booking or as feedback on completion, and how their values are stored.

## Requirements

### Requirement: Field definitions
Booking fields SHALL be defined once in a central list. A field SHALL have a label (at most 200 characters), type `text` (maximum length 1–1000, default 200), `checkbox`, `select` (1–20 choices) or, for feedback only, `checklist` (1–30 items), an optional link URL and a phase "when booking" or "feedback" (then also who gives it: "user", "staff", "both" or "either"). Labels need not be unique.

#### Scenario: Group and resource fields
- **GIVEN** group "3D printing" has the field "Purpose" and "Prusa MK4" in that group has the field "Material colour"
- **WHEN** "jdoe" selects "Prusa MK4" on the booking page
- **THEN** the fields "Purpose" and "Material colour" are shown in this order

### Requirement: Values when booking
Fields with phase "when booking" SHALL be answered like booking attributes (see booking-attributes, "Booking attribute values") when a booking is created or changed. For "any" of a group they SHALL follow the chosen resource.

#### Scenario: Required field missing
- **GIVEN** "Laser cutter" has the required text field "Cost centre"
- **WHEN** "jdoe" books "Laser cutter" without "Cost centre"
- **THEN** the booking is rejected with a message at "Cost centre"

#### Scenario: Value saved
- **GIVEN** "Laser cutter" has the field "Cost centre"
- **WHEN** "jdoe" books "Laser cutter" with "Cost centre" = "4711"
- **THEN** the booking details show "Cost centre: 4711"

### Requirement: Stored values outlive fields
A booking SHALL store the label and the value of each answered field at the time of answering. Changing or removing a field SHALL NOT change stored values. Changing a booking SHALL keep values of fields that no longer exist.

#### Scenario: Field removed
- **GIVEN** a booking of "Laser cutter" with "Cost centre" = "4711"
- **WHEN** the field "Cost centre" is removed from "Laser cutter"
- **THEN** the booking details still show "Cost centre: 4711"

### Requirement: Field values in history and email
Changes of field values SHALL be recorded in the booking history like attributes. The booking confirmation email SHALL list the values of fields asked when booking.

#### Scenario: Value changed by staff
- **GIVEN** a booking of "jdoe" with "Cost centre" = "4711"
- **WHEN** "assistant" changes "Cost centre" to "4712"
- **THEN** the booking has a history entry with field "Cost centre", old value "4711" and new value "4712"

### Requirement: Assign fields to groups and resources
A resource and a resource group SHALL each have zero to 20 assigned fields, ordered, each at most once, each with a flag "required" (never for `checklist`). A field SHALL be assignable to any number of groups and resources. A booking SHALL use the fields of its resource's group, then those of its resource; a field assigned to both SHALL be asked once, at the group's position, and required if either assignment is required.

#### Scenario: Reuse a field
- **GIVEN** the field "Paid by" is assigned to the groups "3D printing" and "Wood shop"
- **WHEN** "jdoe" selects a resource of "Wood shop" on the booking page
- **THEN** the field "Paid by" is shown

#### Scenario: Required in one group only
- **GIVEN** "Paid by" is assigned as required to "3D printing" and not required to "Wood shop"
- **WHEN** "jdoe" books a resource of "Wood shop" without "Paid by"
- **THEN** the booking is created

#### Scenario: Field assigned twice
- **WHEN** a resource is saved with "Paid by" assigned twice
- **THEN** the save is rejected with the message that the field is used twice

#### Scenario: Field of group and resource
- **GIVEN** "Paid by" is assigned to group "3D printing" and, as required, to "Prusa MK4" in that group
- **WHEN** "jdoe" selects "Prusa MK4" on the booking page
- **THEN** "Paid by" is shown once and is required

### Requirement: Changing a field applies everywhere
Changing a field in the list SHALL change it for every group and resource it is assigned to. Answers already stored SHALL keep their label and value (see "Stored values outlive fields").

#### Scenario: Choice added
- **GIVEN** "Paid by" with the choices "Internal team" and "Cost centre" is assigned to "3D printing" and "Wood shop"
- **WHEN** the choice "Invoice" is added to "Paid by"
- **THEN** booking a resource of either group offers "Invoice" for "Paid by"

### Requirement: Delete a field
An authorized user SHALL delete a field after confirmation. Deleting SHALL be rejected while a group or resource has the field assigned; the rejection SHALL name them. Removing an assignment SHALL be allowed.

#### Scenario: Field in use
- **GIVEN** "Paid by" is assigned to group "Wood shop"
- **WHEN** the user deletes "Paid by"
- **THEN** the deletion is rejected with the message that "Wood shop" uses it

#### Scenario: Unused field
- **GIVEN** "Paid by" is not assigned and a booking has "Paid by" = "Invoice"
- **WHEN** the user deletes "Paid by"
- **THEN** "Paid by" no longer exists
- **AND** the booking details still show "Paid by: Invoice"

### Requirement: Booking field pages
Users with "Manage resources" SHALL list fields sorted by name with label, type, phase and the groups and resources using them, and create, edit, copy and delete fields. Copying SHALL keep the label and append "(copy)" to the name. All texts SHALL be available in English and German.

#### Scenario: List shows usage
- **GIVEN** "Paid by" is assigned to "3D printing" and "Wood shop"
- **WHEN** an authorized user opens `/booking-fields`
- **THEN** "Paid by" is listed with "3D printing" and "Wood shop"

#### Scenario: Copy a field
- **GIVEN** the field "Paid by" with the label "Paid by"
- **WHEN** the user copies "Paid by" and saves
- **THEN** the field "Paid by (copy)" exists with the label "Paid by" and the same type and choices

### Requirement: Existing fields after the update
On update, fields of groups and resources SHALL become fields of the list, assigned where they were with their order and "required" flag. Fields with the same label, type, maximum length, choices or items, link, phase and feedback giver SHALL become one field. Stored answers SHALL keep belonging to their field.

#### Scenario: Identical fields merged
- **GIVEN** before the update, groups "3D printing" and "Wood shop" each had a select field "Paid by" with the same choices
- **WHEN** Slotter is updated
- **THEN** the list has one field "Paid by", assigned to both groups

### Requirement: Log field changes
The system SHALL record an event in the event log with acting user and field name when a field is created, changed or deleted.

#### Scenario: Log creation
- **WHEN** a user creates the field "Paid by"
- **THEN** the event log contains an entry naming the user and "Paid by"

### Requirement: Field name
A field SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively). The name SHALL be shown only in administration (field list, resource and group forms, deletion messages, event log, statistics); the label SHALL be shown to users.

#### Scenario: Two fields with the same label
- **GIVEN** the field "Purpose (3D printing)" with the label "Purpose"
- **WHEN** an authorized user saves the field "Purpose (wood shop)" with the label "Purpose"
- **THEN** the field "Purpose (wood shop)" exists with the label "Purpose"

#### Scenario: Name already used
- **GIVEN** the field "Paid by"
- **WHEN** an authorized user saves another field with the name "paid by"
- **THEN** the save is rejected with the message that the name is already used

### Requirement: Names of existing fields
On update, each existing field SHALL get its label as name, trimmed and cut to 100 characters. Where this name is already used, the field SHALL get the name followed by " (2)", " (3)" and so on, in the order the fields were created.

#### Scenario: Same labels numbered on update
- **GIVEN** before the update, the fields "Purpose" of "3D printing" and "Purpose" of "Wood shop" were created in this order and differ
- **WHEN** Slotter is updated
- **THEN** the fields are named "Purpose" and "Purpose (2)", both with the label "Purpose"
