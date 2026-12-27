## ADDED Requirements

### Requirement: Shared booking fields as one dimension
A booking field SHALL be one dimension, however many groups and resources in the scope use it. Fields with the same label SHALL be told apart by the names of the groups and resources using them.

#### Scenario: Field shared by groups
- **GIVEN** the field "Paid by" is assigned to groups "3D printers" and "Wood shop", and a booking of each group has "Paid by" = "Invoice" in the period
- **WHEN** statistics are requested for the period
- **THEN** "Paid by" is one dimension with "Invoice" with 2 bookings

#### Scenario: Two fields with the same label
- **GIVEN** group "3D printers" has the field "Purpose" and group "Wood shop" has another field "Purpose"
- **WHEN** statistics are requested for the period
- **THEN** the dimensions are "Purpose (3D printers)" and "Purpose (Wood shop)"
