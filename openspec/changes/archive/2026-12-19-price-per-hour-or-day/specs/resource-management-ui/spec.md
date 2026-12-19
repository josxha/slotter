## MODIFIED Requirements

### Requirement: Resource list
The resource page SHALL list all resources sorted by group name (resources without group last), then by name, with name, group, price with unit, number of instances, default schedule and booking access ("all" or the role names). The list SHALL be filterable by group.

#### Scenario: List resources
- **GIVEN** "Laser cutter" (group "Laser cutting", 5.00, 1, "Lab", role "Laser"), "Prusa MK4" (group "3D printing", 1.00, 4, "Lab", all) and "Coffee machine" (no group)
- **WHEN** an authorized user opens `/resources`
- **THEN** the order is "Prusa MK4", "Laser cutter", "Coffee machine" with these values

#### Scenario: Filter by group
- **WHEN** the user filters by "3D printing"
- **THEN** only resources of "3D printing" are listed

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

## ADDED Requirements

### Requirement: Price with unit in the resource form
The resource form SHALL take the price as an amount and a unit "per hour" or "per day" in one field. A new resource SHALL start with "per hour". The rules of the price (see resources, "Resource data") SHALL apply to the amount.

#### Scenario: Enter a day price
- **WHEN** the user enters the price 20.00 per day for "Sewing machine" and saves
- **THEN** "Sewing machine" has the price 20.00 per day

#### Scenario: Day price shown in the form
- **GIVEN** "Sewing machine" has the price 20.00 per day
- **WHEN** the user opens the form of "Sewing machine"
- **THEN** the price shows 20.00 per day

#### Scenario: New resource
- **WHEN** the user opens `/resources/new`
- **THEN** the price shows 0.00 per hour
