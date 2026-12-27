## ADDED Requirements

### Requirement: Budget in the event form
The event form SHALL offer "Budget": "none" or one of the budgets the responsible user may charge for the event's period, with its remaining amount. The event page SHALL show the budget to holders of "Manage events".

#### Scenario: Event on a budget
- **GIVEN** "assistant" is a member of "Drone prototype"
- **WHEN** the user chooses responsible "assistant" and budget "Drone prototype" in the event form and saves
- **THEN** the event page shows the budget "Drone prototype"
