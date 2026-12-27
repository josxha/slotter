## MODIFIED Requirements

### Requirement: Participant list
The participant list SHALL show per registration the participant's name and email, registration time, answers, fee with paid mark or "charged to <project>" and purpose, completion mark; cancelled ones only with "show cancelled", with reason. It SHALL offer "remove" with an optional reason, "paid" for uncharged fees above 0 and, after the start, "completed". The waiting list SHALL show per entry the position, name, email, time of joining and answers, and offer "remove" with an optional reason.

#### Scenario: Mark completed
- **GIVEN** the event started and "jdoe" is registered
- **WHEN** "assistant" selects "completed" for "jdoe"
- **THEN** the list shows "jdoe" as completed

#### Scenario: Remove from the waiting list
- **GIVEN** "jdoe" is on the waiting list of an event tomorrow
- **WHEN** "assistant" selects "remove" for "jdoe" in the waiting list and confirms
- **THEN** the waiting list does not show "jdoe"

## ADDED Requirements

### Requirement: Project when registering
If the event's fee is above 0 and the user may charge at least one project for the event's start (see projects, "Who may charge a project"), the event page SHALL offer "Charge to project" with these projects and their remaining budget, empty by default, and with a project chosen the required "Purpose", when registering or joining the waiting list. The event page SHALL show the project and purpose of the user's own registration.

#### Scenario: Register on a project
- **GIVEN** "jdoe" is a member of "Drone prototype" and "Laser cutter introduction" has fee 20.00 and free places
- **WHEN** "jdoe" chooses "Drone prototype", enters the purpose "Training for the prototype" and selects "Register"
- **THEN** "jdoe" is shown as registered with "charged to Drone prototype"
