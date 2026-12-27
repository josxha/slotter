## MODIFIED Requirements

### Requirement: Block form
`/blocks/new` and `/blocks/{id}` SHALL offer resources (multi-select, with selecting all resources of a group or all resources), start date and time, end date and time or "until further notice", blocked instances ("all" or a number) and reason. Devices SHALL be offered below their set; selecting a group or all resources SHALL select its single resources and sets, not their devices. The start SHALL default to now on create. Validation messages SHALL appear at the fields.

#### Scenario: Select a group
- **WHEN** the user selects group "3D printing" in the resource selection
- **THEN** all resources of "3D printing" are selected and can be deselected one by one

#### Scenario: Block a device
- **GIVEN** the set "Prusa MK4" with the devices "Prusa MK4 Left" and "Prusa MK4 Right"
- **WHEN** the user opens `/blocks/new`, selects "Prusa MK4 Right", enters the reason "Broken nozzle" and saves
- **THEN** a block of "Prusa MK4 Right" exists and "Prusa MK4" is not part of it
