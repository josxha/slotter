## ADDED Requirements

### Requirement: Project in the event form
The event form SHALL offer "Project": "none" or one of the projects the responsible user may charge for the event's period, with its remaining budget. The event page SHALL show the project to holders of "Manage events".

#### Scenario: Event on a project
- **GIVEN** "assistant" is a member of "Drone prototype"
- **WHEN** the user chooses responsible "assistant" and project "Drone prototype" in the event form and saves
- **THEN** the event page shows the project "Drone prototype"
