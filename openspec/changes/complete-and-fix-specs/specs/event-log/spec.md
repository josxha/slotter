## MODIFIED Requirements

### Requirement: Event data
Each event SHALL store: time, level (Information, Warning or Error), category, event type, acting user (if any), affected object (type, id and display name, if any), and type-specific details. Actor and affected object names SHALL be stored as text at the time of the event. Names and detail values SHALL be cut to 256 characters. When an account is deleted, its name as actor or affected user SHALL be replaced by "deleted user".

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

### Requirement: Error events
The system SHALL record an unhandled exception in an HTTP request as Error event with the request path, the exception type and the request id shown on the error page. Message and stack trace SHALL go to the technical log only. Other events SHALL NOT store a request id. Errors outside a request (e.g. on pages that update without reloading) SHALL go to the technical log only.

#### Scenario: Unhandled exception
- **WHEN** a request fails with an unhandled exception
- **THEN** an Error event with the request path, exception type and request id is stored, and message and stack trace appear in the technical log but not in the event

### Requirement: Event retention
The system SHALL delete events older than `EventLog:RetentionDays`, at startup and once a day. Default SHALL be 90 days. Values below 1 SHALL be rejected at startup.

#### Scenario: Old events deleted
- **GIVEN** retention of 90 days and an event 91 days old
- **WHEN** the daily cleanup runs
- **THEN** the event is deleted and events 89 days old remain

#### Scenario: Invalid retention
- **WHEN** the application starts with retention 0
- **THEN** startup fails with a configuration error naming the setting

