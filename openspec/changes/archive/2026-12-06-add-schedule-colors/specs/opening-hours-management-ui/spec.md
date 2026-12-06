## ADDED Requirements

### Requirement: Choose a schedule colour
The schedule form SHALL offer the colour of the schedule, with an empty choice for no colour. The list SHALL show the colour of each schedule as a swatch. Copying a schedule SHALL copy its colour.

#### Scenario: Colour in the list
- **GIVEN** "Lab" has colour green
- **WHEN** an authorized user opens the opening hours page
- **THEN** "Lab" is listed with a green swatch

#### Scenario: Copy keeps the colour
- **GIVEN** "Lab" has colour green
- **WHEN** the user copies "Lab"
- **THEN** the new form has colour green
