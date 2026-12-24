## MODIFIED Requirements

### Requirement: Completion role
The completion role SHALL NOT be `Administrator` or `Signed-in users`. The acting user SHALL hold every permission of the completion role when setting or changing it; otherwise the save SHALL be rejected with a message at the completion role.

#### Scenario: Role with more permissions than the organizer
- **GIVEN** role "Staff" holds "Manage users" and "assistant" does not
- **WHEN** "assistant" saves an event with completion role "Staff"
- **THEN** the save is rejected with a message at the completion role

#### Scenario: Role for signed-in users as completion role
- **WHEN** an authorized user saves an event with completion role `Signed-in users`
- **THEN** the save is rejected with a message at the completion role
