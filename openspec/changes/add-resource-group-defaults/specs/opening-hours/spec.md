## MODIFIED Requirements

### Requirement: Delete only unused schedules
The system SHALL delete a schedule together with its windows and exceptions only if no other schedule uses it as parent and no resource group or resource override uses it as default or role schedule. Otherwise deletion SHALL be rejected and the dependent schedules, groups and resources named.

#### Scenario: Delete unused schedule
- **GIVEN** "Lab" is not the parent of any schedule and no resource uses it
- **WHEN** an authorized user deletes "Lab" and confirms
- **THEN** "Lab" with its windows and exceptions no longer exists

#### Scenario: Delete parent rejected
- **GIVEN** "Lab" has parent "Building"
- **WHEN** a user deletes "Building"
- **THEN** the deletion is rejected with the message that "Building" limits "Lab"

#### Scenario: Delete schedule used by a resource rejected
- **GIVEN** "Laser cutter" uses "Lab" as default schedule
- **WHEN** a user deletes "Lab"
- **THEN** the deletion is rejected with the message that "Laser cutter" uses "Lab"

#### Scenario: Delete schedule used by a group rejected
- **GIVEN** group "3D printing" uses "Lab" as default schedule
- **WHEN** a user deletes "Lab"
- **THEN** the deletion is rejected with the message that "3D printing" uses "Lab"
