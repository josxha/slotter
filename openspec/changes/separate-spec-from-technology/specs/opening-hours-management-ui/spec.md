## MODIFIED Requirements

### Requirement: Create and edit a schedule
An authorized user SHALL create and edit a schedule in one form: name, optional parent, optional validity period, per weekday open or closed with one or more time windows, and the list of exceptions. Validation errors SHALL be shown next to the affected field and nothing SHALL be saved while errors exist.

#### Scenario: Create the lab schedule
- **WHEN** an authorized user creates "Lab" with Monday–Thursday 12:30–18:30 and Friday 12:30–15:30 and saves
- **THEN** the schedule is saved, a success message is shown and the list contains "Lab"

#### Scenario: Add a second window to a day
- **WHEN** the user adds a window to Monday and enters 12:30–13:15 and 13:45–18:30
- **THEN** both windows are saved for Monday

#### Scenario: Closing a weekday removes its windows
- **WHEN** the user switches Wednesday to closed and saves
- **THEN** Wednesday has no windows

#### Scenario: Validation error keeps the form
- **WHEN** the user enters overlapping windows and saves
- **THEN** an error is shown at the affected weekday, nothing is saved and the entered values remain

#### Scenario: Copy windows to other weekdays
- **WHEN** the user copies Monday's windows to Tuesday–Thursday
- **THEN** Tuesday–Thursday show the same windows as Monday (saved with the form)

### Requirement: Choose a schedule colour
The schedule form SHALL offer the colour of the schedule, with an empty choice for no colour. The list SHALL show the colour of each schedule. Copying a schedule SHALL copy its colour.

#### Scenario: Colour in the list
- **GIVEN** "Lab" has colour green
- **WHEN** an authorized user opens the opening hours page
- **THEN** "Lab" is listed with colour green

#### Scenario: Copy keeps the colour
- **GIVEN** "Lab" has colour green
- **WHEN** the user copies "Lab"
- **THEN** the new form has colour green

