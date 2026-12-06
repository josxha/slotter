# event-log Specification

## Purpose

Records business events in the database so authorized users can trace who did what and which errors occurred, deletes them after a configured time, and writes a structured technical log for operators.

## Requirements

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

### Requirement: Authentication events
The system SHALL record: sign-in succeeded (Information), sign-in failed (Warning), account locked out (Warning), account created (Information), account deleted (Information). Sign-in events SHALL include the sign-in method (local, LDAP, external provider). Passwords SHALL never be recorded.

#### Scenario: Failed local sign-in
- **WHEN** a user enters a wrong password for user name "anna"
- **THEN** a Warning event "sign-in failed" with method local and user name "anna" is stored

#### Scenario: LDAP sign-in
- **WHEN** user "anna" signs in through LDAP
- **THEN** an Information event "sign-in succeeded" with method LDAP and actor "anna" is stored

#### Scenario: Account created through LDAP
- **WHEN** the first LDAP sign-in creates a local account for "ben"
- **THEN** an Information event "account created" with affected user "ben" is stored

### Requirement: Role events
The system SHALL record each role change: role created, renamed, permissions changed (added and removed permissions in the details), deleted, member added, member removed.

#### Scenario: Permission removed
- **WHEN** an administrator removes permission "Manage opening hours" from role "HiWi"
- **THEN** an event "role permissions changed" with affected role "HiWi" and the removed permission in the details is stored

### Requirement: Opening hours events
The system SHALL record when an opening hours schedule is created, changed or deleted, with the acting user and the schedule name.

#### Scenario: Schedule deleted
- **WHEN** user "anna" deletes schedule "Lab"
- **THEN** an event "schedule deleted" with actor "anna" and affected schedule "Lab" is stored

### Requirement: Error events
The system SHALL record an unhandled exception in an HTTP request as Error event with the request path, the exception type and the request id shown on the error page. Message and stack trace SHALL go to the technical log only. Other events SHALL NOT store a request id. Exceptions inside interactive components SHALL go to the technical log only.

#### Scenario: Unhandled exception
- **WHEN** a request fails with an unhandled exception
- **THEN** an Error event with the request path, exception type and request id is stored, and message and stack trace appear in the technical log but not in the event

### Requirement: Recording does not affect operations
Failure to store an event SHALL NOT make the triggering operation fail. The failure SHALL be written to the technical log.

#### Scenario: Database write fails
- **GIVEN** the event cannot be stored
- **WHEN** a role is created
- **THEN** the role is created and the technical log contains an error about the lost event

### Requirement: Event retention
The system SHALL delete events older than the configured number of retention days, at startup and once a day. Default SHALL be 90 days. Values below 1 SHALL be rejected at startup.

#### Scenario: Old events deleted
- **GIVEN** retention of 90 days and an event 91 days old
- **WHEN** the daily cleanup runs
- **THEN** the event is deleted and events 89 days old remain

#### Scenario: Invalid retention
- **WHEN** the application starts with retention 0
- **THEN** startup fails with a configuration error naming the setting

### Requirement: Technical log output
The system SHALL write the technical log as structured JSON lines to the console and to a daily rolling file in a configured directory, keeping a configured number of files (default 30). A file SHALL roll over at a configured size (default 100 MB) instead of stopping. Log levels SHALL be configured in one place (`Serilog:MinimumLevel`). Recorded events SHALL also appear in the technical log.

#### Scenario: Rolling file
- **GIVEN** 30 kept files
- **WHEN** the 31st daily file is created
- **THEN** the oldest file is deleted

#### Scenario: Event mirrored
- **WHEN** an event is recorded
- **THEN** the technical log contains a line with its type, level and actor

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
