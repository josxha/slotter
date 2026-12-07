## ADDED Requirements

### Requirement: Sort and search the resource list
The resource list SHALL be sortable by clicking the column header of name, group, price, instances, default schedule or booking access, ascending or descending. A search field SHALL filter it by name, group and default schedule, case-insensitive. Without a sorted column the order of "Resource list" applies.

#### Scenario: Sort and search
- **GIVEN** resources "Laser cutter", "Prusa MK4" and "Coffee machine"
- **WHEN** the user sorts by name descending and searches "c"
- **THEN** the order is "Laser cutter", "Coffee machine"

#### Scenario: No match
- **WHEN** the user searches "xyz"
- **THEN** the list says that no entries match the search or filters
