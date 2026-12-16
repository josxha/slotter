## MODIFIED Requirements

### Requirement: Who may register
A signed-in user SHALL register for an event if it is scheduled, has registration on, has not started, has a place left, the user is not registered for it and the user has registration access (holds a selected role, or access is "all signed-in users"; `Administrator` always has access). The permission "Book resources" SHALL NOT be required. Otherwise the registration SHALL be rejected with the reason; users who may not view the event (see "Viewing an event") SHALL get "not found".

#### Scenario: Missing prerequisite role
- **GIVEN** "Advanced 3D printing" is restricted to "3D printing basics" and "jdoe" does not hold it
- **WHEN** "jdoe" tries to register
- **THEN** the registration is rejected with "not found"

#### Scenario: Manager without the role
- **GIVEN** the same event and "assistant" holds "Manage events" but not "3D printing basics"
- **WHEN** "assistant" opens the event
- **THEN** the page shows "no permission for this event" instead of "Register"

#### Scenario: New user without permissions
- **GIVEN** "Laser cutter introduction" with access "all signed-in users" and "max" holds no role
- **WHEN** "max" registers
- **THEN** "max" is registered

#### Scenario: Already started
- **GIVEN** the event started 10 minutes ago
- **WHEN** "jdoe" tries to register
- **THEN** the registration is rejected with "registration closed"

