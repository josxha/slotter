## MODIFIED Requirements

### Requirement: Participant list
The participant list SHALL show per registration the participant's name and email, registration time, answers, fee with paid mark or "paid via <project>" and purpose, completion mark; cancelled ones only with "show cancelled", with reason. It SHALL offer "remove" with an optional reason, "paid" for uncharged fees above 0 and, after the start, "completed". The waiting list SHALL show per entry the position, name, email, time of joining and answers, and offer "remove" with an optional reason.

#### Scenario: Mark completed
- **GIVEN** the event started and "jdoe" is registered
- **WHEN** "assistant" selects "completed" for "jdoe"
- **THEN** the list shows "jdoe" as completed

#### Scenario: Remove from the waiting list
- **GIVEN** "jdoe" is on the waiting list of an event tomorrow
- **WHEN** "assistant" selects "remove" for "jdoe" in the waiting list and confirms
- **THEN** the waiting list does not show "jdoe"

## ADDED Requirements

### Requirement: Payment choice when registering
If the event's fee is above 0 and the user may charge at least one project for the event's period (see projects, "Who may charge a project"), the event page SHALL ask for "Payment" and "Purpose" (see projects, "Purpose of a charge") when registering or joining the waiting list, like the booking page (see booking-ui, "Payment choice on the booking page", "Projects without enough budget"). It SHALL show the project of the user's own registration, "reserved" while waiting.

#### Scenario: Register on a project
- **GIVEN** "jdoe" is a member of "Drone prototype" and "Laser cutter introduction" has fee 20.00 and free places
- **WHEN** "jdoe" chooses "Drone prototype" in "Payment", enters the purpose "Training for the prototype" and selects "Register"
- **THEN** "jdoe" is shown as registered with "paid via Drone prototype"
