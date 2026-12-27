## MODIFIED Requirements

### Requirement: Sums per group and in total
The statistics SHALL sum the measures of a resource group's resources for each group and of all resources as total. Changing a resource's group SHALL move all its counted bookings to the new group.

#### Scenario: Group sum
- **GIVEN** "Prusa MK4" with 3 booked hours and "Bambu X1" with 2 booked hours are in group "3D printers"
- **WHEN** statistics are requested for the period
- **THEN** "3D printers" has 5 booked hours
