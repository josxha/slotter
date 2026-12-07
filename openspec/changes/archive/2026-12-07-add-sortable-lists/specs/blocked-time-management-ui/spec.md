## ADDED Requirements

### Requirement: Sort and search the blocked time list
The blocked time list SHALL be sortable by clicking the column header of period (by start), resources, instances, reason or creator. A search field SHALL filter the loaded entries by resources, reason or event name and creator, case-insensitive.

#### Scenario: Search by reason
- **GIVEN** blocked times with reasons "Maintenance" and "Inventory"
- **WHEN** the user searches "maint"
- **THEN** only the blocked time "Maintenance" is listed
