## MODIFIED Requirements

### Requirement: Breakdown dimensions
The statistics SHALL offer these dimensions: each option assigned to a resource in the scope, each booking attribute of type `select` or `checkbox`, each booking field of type `select` or `checkbox` of the scope's resources and groups, and each user attribute that the operator enabled for statistics in its configuration (default: not enabled). Booking fields SHALL be matched by field; answers of deleted fields SHALL NOT count.

#### Scenario: Field of another group
- **GIVEN** group "3D printers" has field "Material" and group "Wood shop" has field "Wood type"
- **WHEN** statistics are requested for scope "3D printers"
- **THEN** "Material" is a dimension and "Wood type" is not

#### Scenario: User attribute not enabled for statistics
- **GIVEN** user attribute "Student number" that is not enabled for statistics
- **WHEN** statistics are requested for the period
- **THEN** "Student number" is not a dimension

### Requirement: Shared booking fields as one dimension
A booking field SHALL be one dimension, however many groups and resources in the scope use it. Its dimension SHALL be named by the field's name.

#### Scenario: Field shared by groups
- **GIVEN** the field "Paid by" is assigned to groups "3D printers" and "Wood shop", and a booking of each group has "Paid by" = "Invoice" in the period
- **WHEN** statistics are requested for the period
- **THEN** "Paid by" is one dimension with "Invoice" with 2 bookings

#### Scenario: Two fields with the same label
- **GIVEN** group "3D printers" has the field "Purpose (3D printers)" and group "Wood shop" has the field "Purpose (wood shop)", both with the label "Purpose"
- **WHEN** statistics are requested for the period
- **THEN** the dimensions are "Purpose (3D printers)" and "Purpose (wood shop)"

## ADDED Requirements

### Requirement: Options with the same shown name as one dimension
Options shown with the same name in the content language (see resource-options, "Shown option name"), compared case-insensitively after trimming, SHALL be one dimension, named by that shown name in the UI language. Their values SHALL be matched by the value name stored with the booking.

#### Scenario: Options with the same display name
- **GIVEN** "Prusa MK4" uses the option "Material" and "Prusa Mini" uses the option "Material (no TPU)" with the display name "Material"
- **AND** a booking of each has "PLA" in the period
- **WHEN** statistics are requested for the period
- **THEN** "Material" is one dimension with "PLA" with 2 bookings
