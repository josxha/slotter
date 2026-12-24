## Purpose

Templates for recurring events: their data, who manages them, how events are created from them and which fields a template fixes.

## ADDED Requirements

### Requirement: Manage event templates permission
The permission catalog SHALL contain "Manage event templates". Only its holders SHALL create, change, copy and delete event templates. Creating an event from a template SHALL require "Manage events" and SHALL NOT require "Manage event templates". Every holder of "Manage events" SHALL see and use all templates.

#### Scenario: Organizer without template permission
- **GIVEN** a user who holds only "Manage events"
- **WHEN** the user creates an event from the template "Laser cutter introduction"
- **THEN** the event is saved

### Requirement: Event template data
An event template SHALL have the data of an event (see events, "Event data", "Used and blocked resources"; event-registration, "Registration settings", "Registration questions") with the same limits, except start and end: a duration instead (1 minute to 365 days) and an optional responsible user. It SHALL also have "fixed fields", on or off (default off). Template names SHALL NOT be unique.

#### Scenario: Save an introduction template
- **WHEN** an authorized user saves the template "Laser cutter introduction" with duration 1:30, 5 places, using "Laser cutter", registration for all signed-in users and the required checkbox question "I passed the online quiz"
- **THEN** the template exists with these values

#### Scenario: Missing duration
- **WHEN** a template is saved with duration 0:00
- **THEN** the save is rejected with a message at the duration

### Requirement: Template checks
Saving a template SHALL check its fields like an event (see events, event-registration), except checks that need a period: availability of resources, conflicting bookings and the start. Completion roles SHALL be held by the user who saves the template; the responsible user, if set, SHALL be an active account that holds them.

#### Scenario: Completion role the template manager does not hold
- **GIVEN** "assistant" holds "Manage event templates" but not the role "Laser"
- **WHEN** "assistant" saves a template with completion role "Laser"
- **THEN** the save is rejected with a message at the completion roles

### Requirement: Create an event from a template
An event created from a template SHALL start with all values of the template; its end SHALL be the start plus the duration. Without responsible user in the template, the creating user SHALL be responsible. The event SHALL be checked and saved like any new event. Later changes of the template SHALL NOT change existing events.

#### Scenario: Next introduction
- **GIVEN** the template "Laser cutter introduction" with duration 1:30 using "Laser cutter" and no responsible user
- **WHEN** "assistant" creates an event from it starting Thursday 09:45
- **THEN** a scheduled event "Laser cutter introduction" Thursday 09:45–11:15 using "Laser cutter" with responsible "assistant" exists

#### Scenario: Template changed later
- **GIVEN** an event created from the template "Laser cutter introduction" with 5 places
- **WHEN** an authorized user changes the template to 8 places
- **THEN** the event still has 5 places

### Requirement: Fixed fields
An event created from a template with fixed fields SHALL keep the template's values in all fields except start and end; the end SHALL follow the start by the template's duration. The event SHALL remember that its fields are fixed. Holders of "Manage event templates" SHALL change every field of such an event, which keeps it fixed for others.

#### Scenario: Only the start is taken
- **GIVEN** the template "Laser cutter introduction" with fixed fields, duration 1:30 and 5 places
- **WHEN** a user who holds only "Manage events" creates an event from it starting Thursday 09:45 with 8 places
- **THEN** the save is rejected with "These fields are fixed by the template: Places"

#### Scenario: Move a fixed event
- **GIVEN** an event from a template with fixed fields Thursday 09:45–11:15
- **WHEN** a user who holds only "Manage events" moves its start to Friday 10:00
- **THEN** the event is Friday 10:00–11:30

#### Scenario: Template manager changes a fixed event
- **GIVEN** an event from a template with fixed fields and 5 places
- **WHEN** a user who holds "Manage events" and "Manage event templates" changes it to 8 places
- **THEN** the change is saved

### Requirement: Templates of deleted resources, roles and accounts
Deleting a resource SHALL remove it from all templates. Deleting a role SHALL remove it from the registration access and completion roles of all templates. Deleting an account SHALL remove it as responsible user from all templates. Templates SHALL NOT block these deletions.

#### Scenario: Role deleted
- **GIVEN** the template "Advanced 3D printing" has completion role "3D printing advanced"
- **WHEN** the role "3D printing advanced" is deleted
- **THEN** the template remains without completion role

### Requirement: Delete an event template
An authorized user SHALL delete a template after confirmation. Events created from it SHALL remain unchanged, fixed fields included.

#### Scenario: Delete a used template
- **GIVEN** an event created from the template "Laser cutter introduction"
- **WHEN** an authorized user deletes the template and confirms
- **THEN** the template no longer exists and the event is unchanged

### Requirement: Event log entries for event templates
The system SHALL record "event template created", "event template changed" and "event template deleted" with the acting user and the template name. Changes SHALL list the names of changed fields.

#### Scenario: Log a deletion
- **WHEN** "admin" deletes the template "Laser cutter introduction"
- **THEN** the event log contains "event template deleted" naming "admin" and "Laser cutter introduction"
