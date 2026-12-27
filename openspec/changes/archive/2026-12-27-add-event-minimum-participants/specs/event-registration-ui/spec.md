## ADDED Requirements

### Requirement: Minimum participants in the event form
For the options "All signed-in users can register" and "Only holders of selected roles can register" the event form and the template form SHALL offer the minimum number of participants and its deadline as amount and unit ("minutes", "hours", "days"). For "No registration required" these fields SHALL be hidden and the minimum SHALL be removed.

#### Scenario: Set a minimum
- **WHEN** the user selects "All signed-in users can register"
- **AND** the user enters minimum 4 and deadline 2 "days" and saves
- **THEN** the event page shows the minimum of 4 participants

#### Scenario: No registration hides the minimum
- **WHEN** the user selects "No registration required"
- **THEN** the minimum and the deadline are not shown

### Requirement: Minimum participants on the event page
Until its deadline, the page of a scheduled event with a minimum SHALL show to everyone who may view it the minimum and the date and time of the deadline, and that the event is cancelled if fewer participants are registered then. After the deadline the note SHALL NOT be shown.

#### Scenario: Note before the deadline
- **GIVEN** "3D printing workshop" on Friday 14:00 has minimum 4 and deadline 2 days
- **WHEN** "jdoe" opens the event on Monday
- **THEN** the page shows minimum 4 participants and deadline Wednesday 14:00

#### Scenario: No note after the deadline
- **GIVEN** the deadline of "3D printing workshop" passed with 4 registered participants
- **WHEN** "jdoe" opens the event
- **THEN** no minimum is shown
