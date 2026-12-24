## MODIFIED Requirements

### Requirement: Completion role
No completion role SHALL be `Administrator` or `Signed-in users`. Each completion role SHALL be held by the user who adds it and by the event's responsible user; holding the same permissions through other roles SHALL NOT count. Otherwise the save SHALL be rejected with a message at the completion roles. Completion roles the event already has, or takes unchanged from a template, SHALL be checked again only against a new responsible user.

#### Scenario: Role with more permissions than the organizer
- **GIVEN** role "Staff" holds "Manage users" and "assistant" does not
- **WHEN** "assistant" saves an event with completion role "Staff"
- **THEN** the save is rejected with a message at the completion roles

#### Scenario: Role without permissions the organizer does not hold
- **GIVEN** role "Laser" holds no permission and "assistant" does not hold "Laser"
- **WHEN** "assistant" saves an event with completion role "Laser"
- **THEN** the save is rejected with a message at the completion roles

#### Scenario: Responsible user without the role
- **GIVEN** "assistant" holds "Laser" and "ben" does not
- **WHEN** "assistant" saves an event with responsible user "ben" and completion role "Laser"
- **THEN** the save is rejected with a message at the completion roles

#### Scenario: Role for signed-in users as completion role
- **WHEN** an authorized user saves an event with completion role `Signed-in users`
- **THEN** the save is rejected with a message at the completion roles

#### Scenario: Completion role from a template
- **GIVEN** the template "Laser cutter introduction" with completion role "Laser" and responsible user "trainer", who holds "Laser"
- **AND** "assistant" does not hold "Laser"
- **WHEN** "assistant" creates an event from the template
- **THEN** the event is saved with completion role "Laser"
