## MODIFIED Requirements

### Requirement: Table of measures
The page SHALL show a table with one row per resource in the scope, grouped by resource group (groups sorted by name, resources by name), with number of bookings, booked hours and revenue. Each group SHALL have a sum row; the table SHALL end with a total row.

#### Scenario: Rows and sums
- **GIVEN** "Prusa MK4" with 3 booked hours and "Bambu X1" with 2 booked hours in group "3D printers"
- **WHEN** the user opens `/statistics`
- **THEN** the table shows "Bambu X1", "Prusa MK4" and a sum row "3D printers" with 5 booked hours
