## MODIFIED Requirements

### Requirement: Registration settings in the event form
The event form SHALL offer one choice "Registration" with the options "No registration required", "All signed-in users can register" and "Only holders of selected roles can register", the last with the role selection. For the second and third option it SHALL offer the completion role (roles the user may pass on, without `Administrator`) and a list of questions with label, type, choices or maximum length, required and link, which can be added, removed and reordered.

#### Scenario: Add a quiz question
- **WHEN** the user selects "All signed-in users can register"
- **AND** the user adds a required checkbox "I passed the online quiz" with link `https://example.org/quiz` and saves
- **THEN** the event page shows the question with the label as link

#### Scenario: No registration hides the settings
- **WHEN** the user selects "No registration required"
- **THEN** the completion role and the questions are not shown

#### Scenario: Restricted registration
- **WHEN** the user selects "Only holders of selected roles can register"
- **THEN** the role selection is shown
