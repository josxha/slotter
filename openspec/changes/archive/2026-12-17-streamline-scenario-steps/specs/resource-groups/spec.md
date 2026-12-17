## MODIFIED Requirements

### Requirement: Group pages
Users with "Manage resources" SHALL list groups sorted by name with the number of resources, and create, edit and delete groups. All texts SHALL be available in English and German.

#### Scenario: List groups
- **GIVEN** "Laser cutting" with 1 resource and "3D printing" with 3 resources
- **WHEN** an authorized user opens `/resource-groups`
- **THEN** "3D printing" (3) is listed before "Laser cutting" (1)
