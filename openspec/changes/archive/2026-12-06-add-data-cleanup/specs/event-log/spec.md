## MODIFIED Requirements

### Requirement: Event data
Each event SHALL store: time (UTC), level (Information, Warning or Error), category, event type, acting user (if any), affected object (type, id and display name, if any), and type-specific details. Actor and affected object names SHALL be stored as text at the time of the event. Names and detail values SHALL be cut to 256 characters. When an account is deleted, its name as actor or affected user SHALL be replaced by "deleted user".

#### Scenario: Event with actor and affected object
- **WHEN** user "anna" adds user "ben" to role "HiWi"
- **THEN** an event is stored with level Information, category Roles, actor "anna", affected object of type User named "ben", and the role name "HiWi" in the details

#### Scenario: Event without actor
- **WHEN** a sign-in fails for an unknown user name
- **THEN** an event is stored without actor and with the entered user name in the details

#### Scenario: Long detail value
- **WHEN** an event is recorded with a 5000-character entered user name
- **THEN** the stored and logged value has 256 characters

#### Scenario: Names stay after account deletion
- **GIVEN** an event with actor "anna"
- **WHEN** the account "anna" is deleted
- **THEN** the event shows actor "deleted user"

## ADDED Requirements

### Requirement: Names of deleted accounts in details
When an account is deleted, detail values naming it SHALL be replaced by "deleted user": user names stored with the account id, user names equal to its current name ignoring case, and its name as responsible user in event changes. New entries SHALL store the account id with a user name.

#### Scenario: Failed sign-in with other casing
- **GIVEN** a failed sign-in for "BEN"
- **WHEN** the account "ben" is deleted
- **THEN** the event shows "deleted user" as user name

#### Scenario: Renamed account
- **GIVEN** a booking event recorded for "oldben", whose account is now named "ben"
- **WHEN** the account "ben" is deleted
- **THEN** the event shows "deleted user" as user name
