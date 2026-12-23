## MODIFIED Requirements

### Requirement: Registration settings
An event SHALL have registration on or off (default off). With registration on it SHALL have a registration access, "all signed-in users" (default) or "holders of at least one selected role", and zero or more completion roles. Saving with access "selected roles" and no role SHALL be rejected. The places of the event SHALL limit the registrations; no places = no limit.

#### Scenario: Introduction for a trained group
- **WHEN** an authorized user saves "Advanced 3D printing" with registration on, access restricted to role "3D printing basics", 5 places and completion role "3D printing advanced"
- **THEN** the event shows these registration settings

#### Scenario: Restricted without role
- **WHEN** an event is saved with registration access "selected roles" and no role
- **THEN** the save is rejected with a message at the registration access

#### Scenario: Several completion roles
- **WHEN** an authorized user saves "Workshop introduction" with registration on and completion roles "Workshop basics" and "Laser"
- **THEN** the event has the completion roles "Workshop basics" and "Laser"

### Requirement: Completion role
No completion role SHALL be `Administrator`. Each completion role SHALL be held by the user who adds it and by the event's responsible user; holding the same permissions through other roles SHALL NOT count. Otherwise the save SHALL be rejected with a message at the completion roles. Completion roles the event already has SHALL be checked again only against a new responsible user.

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

### Requirement: Event changes and registrations
Saving an event SHALL be rejected if its places are below its registered participants or registration is turned off while participants are registered. Changing access, completion roles or questions SHALL NOT affect existing registrations.

#### Scenario: Fewer places than participants
- **GIVEN** an event with 3 registered participants
- **WHEN** an authorized user saves it with 2 places
- **THEN** the save is rejected with a message at the places

### Requirement: Completion
After the start of an event a user with "Manage events" SHALL mark registered participants as completed, with time and acting user. The mark SHALL add the participant to each completion role they lack. The acting user SHALL hold each of these roles at that moment; otherwise the mark SHALL be rejected with "you do not hold the completion role" and add none. Removing the mark SHALL NOT remove roles. Cancelled registrations SHALL NOT be marked.

#### Scenario: Introduction completed
- **GIVEN** "Laser cutter introduction" with completion role "Laser" has started, "assistant" holds "Laser" and "jdoe" is registered
- **WHEN** "assistant" marks "jdoe" as completed
- **THEN** "jdoe" holds "Laser" and may book "Laser cutter" restricted to "Laser"

#### Scenario: Several completion roles granted
- **GIVEN** "Workshop introduction" with completion roles "Workshop basics" and "Laser" has started, "assistant" holds both, "jdoe" is registered and holds "Workshop basics"
- **WHEN** "assistant" marks "jdoe" as completed
- **THEN** "jdoe" holds "Workshop basics" and "Laser"

#### Scenario: Completion role with permissions the organizer lacks
- **GIVEN** "Staff training" with completion role "Staff" (holds "Manage users") has started, "assistant" holds "Manage events" but not "Manage users" and is registered
- **WHEN** "assistant" marks their own registration as completed
- **THEN** the change is rejected and "assistant" does not hold "Staff"

#### Scenario: One of several completion roles the organizer does not hold
- **GIVEN** "Workshop introduction" with completion roles "Workshop basics" and "Laser" has started, "assistant" holds "Manage events" and "Workshop basics" but not "Laser" and "jdoe" is registered
- **WHEN** "assistant" marks "jdoe" as completed
- **THEN** the change is rejected and "jdoe" holds neither "Workshop basics" nor "Laser"

#### Scenario: Before the start
- **WHEN** "assistant" tries to mark a participant of an event that has not started
- **THEN** the change is rejected with "event has not started"
