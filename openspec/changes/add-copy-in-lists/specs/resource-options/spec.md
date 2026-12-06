## ADDED Requirements

### Requirement: Copy an option
The option list SHALL offer "copy" for every option. It SHALL open the new option form filled with the description and all values with their prices, price modes and roles, and the name followed by "(copy)". Nothing SHALL be saved until the user saves the form.

#### Scenario: Similar material list
- **GIVEN** an option "Material" with the values "Acrylic" and "Wood"
- **WHEN** the user chooses "copy", renames it to "Material (large)" and saves
- **THEN** "Material (large)" exists with the values "Acrylic" and "Wood", and "Material" is unchanged
