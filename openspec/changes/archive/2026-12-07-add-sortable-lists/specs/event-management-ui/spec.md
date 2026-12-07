## ADDED Requirements

### Requirement: Sort and search the event list
The "Manage" tab SHALL be sortable by clicking the column header of name, period (by start), resources, registered participants, fee or responsible user. A search field SHALL filter the loaded events by name, resources and responsible user, case-insensitive.

#### Scenario: Sort by name
- **GIVEN** upcoming events "Resin workshop" and "Laser introduction"
- **WHEN** the user sorts the "Manage" tab by name
- **THEN** "Laser introduction" is listed first
