# event-templates Specification

## Purpose

Templates for recurring events: their data, who manages them and how events are created from them.

## Requirements

### Requirement: Manage event templates permission
The permission catalog SHALL contain "Manage event templates". Only its holders SHALL create, change, copy and delete event templates. Creating an event from a template SHALL require "Manage events" and SHALL NOT require "Manage event templates". Every holder of "Manage events" SHALL see and use all templates.

#### Scenario: Organizer without template permission
- **GIVEN** a user who holds only "Manage events"
- **WHEN** the user creates an event from the template "Laser cutter introduction"
- **THEN** the event is saved

### Requirement: Event template data
An event template SHALL have the data of an event (see events, "Event data", "Used and blocked resources"; event-registration, "Registration settings", "Registration questions"; event-minimum-participants, "Minimum participants setting") with the same limits, except start, end and responsible user: a duration instead of start and end (1 minute to 365 days) and no responsible user. Template names SHALL NOT be unique.

#### Scenario: Save an introduction template
- **WHEN** an authorized user saves the template "Laser cutter introduction" with duration 90 minutes, 5 places, using "Laser cutter", registration for all signed-in users and the required checkbox question "I passed the online quiz"
- **THEN** the template exists with these values

#### Scenario: Missing duration
- **WHEN** a template is saved with duration 0 minutes
- **THEN** the save is rejected with a message at the duration

#### Scenario: Template with a minimum
- **WHEN** an authorized user saves the template "3D printing workshop" with registration on, 10 places, minimum 4 and deadline 2 days
- **THEN** the template exists with minimum 4 and deadline 2 days

### Requirement: Template checks
Saving a template SHALL check its fields like an event (see events, event-registration), except the booking rules of used resources, availability of resources, conflicting bookings, the start and the responsible user; these are checked when an event is created. Completion roles added by a save SHALL be held by the user who saves the template.

#### Scenario: Completion role the template manager does not hold
- **GIVEN** "assistant" holds "Manage event templates" but not the role "Laser"
- **WHEN** "assistant" saves a template with completion role "Laser"
- **THEN** the save is rejected with a message at the completion roles

### Requirement: Create an event from a template
An event created from a template SHALL start with all values of the template; its end SHALL be the start plus the duration. The creating user SHALL be responsible. The user SHALL change any value before saving, the responsible user included. The event SHALL be checked like any new event, completion roles and used resources included. Later changes of the template SHALL NOT change existing events.

#### Scenario: Next introduction
- **GIVEN** the template "Laser cutter introduction" with duration 90 minutes using "Laser cutter"
- **WHEN** "assistant" creates an event from it starting Thursday 09:45
- **THEN** a scheduled event "Laser cutter introduction" Thursday 09:45–11:15 using "Laser cutter" with responsible "assistant" exists

#### Scenario: Change values from the template
- **GIVEN** the template "Laser cutter introduction" with 5 places
- **WHEN** a user who holds only "Manage events" creates an event from it starting Thursday 09:45 with 8 places
- **THEN** the event is saved with 8 places

#### Scenario: Completion role the organizer does not hold
- **GIVEN** the template "Laser cutter introduction" with completion role "Laser" and "assistant" does not hold "Laser"
- **WHEN** "assistant" creates an event from it starting Thursday 09:45
- **THEN** the save is rejected with a message at the completion roles

#### Scenario: Responsible user may not use a machine
- **GIVEN** the template "Laser cutter introduction" using "Laser cutter" and "ben" may not book "Laser cutter"
- **WHEN** an authorized user creates an event from it with responsible "ben"
- **THEN** the save is rejected naming "Laser cutter"

#### Scenario: Template changed later
- **GIVEN** an event created from the template "Laser cutter introduction" with 5 places
- **WHEN** an authorized user changes the template to 8 places
- **THEN** the event still has 5 places

### Requirement: Templates of deleted resources, roles and accounts
Deleting a resource SHALL remove it from all templates. Deleting a role SHALL remove it from the registration access and completion roles of all templates. Templates SHALL NOT block these deletions or the deletion of an account.

#### Scenario: Role deleted
- **GIVEN** the template "Advanced 3D printing" has completion role "3D printing advanced"
- **WHEN** the role "3D printing advanced" is deleted
- **THEN** the template remains without completion role

### Requirement: Delete an event template
An authorized user SHALL delete a template after confirmation. Events created from it SHALL remain unchanged.

#### Scenario: Delete a used template
- **GIVEN** an event created from the template "Laser cutter introduction"
- **WHEN** an authorized user deletes the template and confirms
- **THEN** the template no longer exists and the event is unchanged

### Requirement: Event log entries for event templates
The system SHALL record "event template created", "event template changed" and "event template deleted" with the acting user and the template name. Changes SHALL list the names of changed fields.

#### Scenario: Log a deletion
- **WHEN** "admin" deletes the template "Laser cutter introduction"
- **THEN** the event log contains "event template deleted" naming "admin" and "Laser cutter introduction"
