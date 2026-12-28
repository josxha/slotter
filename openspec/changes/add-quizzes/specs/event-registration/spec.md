## MODIFIED Requirements

### Requirement: Registration settings
An event SHALL have registration on or off (default off). With registration on it SHALL have a registration access, "all signed-in users" (default) or "holders of at least one selected role", zero or more completion roles and an optional required quiz. Saving with access "selected roles" and no role SHALL be rejected. The places of the event SHALL limit the registrations; no places = no limit.

#### Scenario: Introduction for a trained group
- **WHEN** an authorized user saves "Advanced 3D printing" with registration on, access restricted to role "3D printing basics", 5 places and completion role "3D printing advanced"
- **THEN** the event shows these registration settings

#### Scenario: Restricted without role
- **WHEN** an event is saved with registration access "selected roles" and no role
- **THEN** the save is rejected with a message at the registration access

#### Scenario: Several completion roles
- **WHEN** an authorized user saves "Workshop introduction" with registration on and completion roles "Workshop basics" and "Laser"
- **THEN** the event has the completion roles "Workshop basics" and "Laser"

#### Scenario: Event with a required quiz
- **WHEN** an authorized user saves "Laser cutter introduction" with registration on and required quiz "Laser safety"
- **THEN** the event requires the quiz "Laser safety"

## ADDED Requirements

### Requirement: Required quiz
If an event requires a quiz, a user SHALL register or join its waiting list only while holding a valid pass of that quiz (see quizzes, "Valid pass"), in addition to "Who may register". Otherwise the request SHALL be rejected with "quiz not passed". Registering from the waiting list SHALL need a valid pass again. A registration SHALL NOT be checked again later. Changing or removing the required quiz SHALL NOT affect existing registrations.

#### Scenario: Quiz not passed
- **GIVEN** "Laser cutter introduction" requires the quiz "Laser safety" and "jdoe" holds no valid pass of it
- **WHEN** "jdoe" tries to register
- **THEN** the registration is rejected with "quiz not passed"

#### Scenario: Quiz passed
- **GIVEN** "Laser cutter introduction" requires the quiz "Laser safety" and "jdoe" passed it
- **WHEN** "jdoe" registers
- **THEN** "jdoe" is registered

#### Scenario: Pass expires after registering
- **GIVEN** "jdoe" registered for "Laser cutter introduction" with a valid pass of "Laser safety"
- **WHEN** the pass of "jdoe" expires before the event
- **THEN** "jdoe" stays registered
