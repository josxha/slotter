## Purpose

Pages to list, create, change, copy and delete event templates, and the choice of a template when creating an event.

## ADDED Requirements

### Requirement: Event templates navigation entry
Holders of "Manage event templates" SHALL see the entry "Event templates" under the heading "Resources" of the administration navigation. Only they SHALL access `/event-templates`, `/event-templates/new` and `/event-templates/{id}/edit`.

#### Scenario: Without permission
- **GIVEN** a user who holds every permission but not "Manage event templates"
- **WHEN** the user opens `/event-templates`
- **THEN** the access denied page is shown

### Requirement: Event template list
`/event-templates` SHALL list all templates sorted by name with name, duration, used and blocked resources, places, registration and whether fields are fixed. It SHALL offer "New template", and per template edit, copy and delete with confirmation. A search field SHALL filter by name and resources, case-insensitive.

#### Scenario: List templates
- **GIVEN** templates "Resin workshop" and "Laser cutter introduction" with fixed fields
- **WHEN** an authorized user opens `/event-templates`
- **THEN** "Laser cutter introduction" is listed first and shown with fixed fields

### Requirement: Event template form
`/event-templates/new` and `/event-templates/{id}/edit` SHALL offer the fields of the event form (see event-management-ui, "Event form"; event-registration-ui, "Registration settings in the event form") with a duration in hours and minutes instead of start and end, an optional responsible user and "Fixed fields". Validation messages SHALL appear at the fields.

#### Scenario: Fix the fields
- **WHEN** the user enters "Laser cutter introduction", duration 1:30, turns on "Fixed fields" and saves
- **THEN** the template list shows "Laser cutter introduction" with fixed fields

### Requirement: Copy an event template
The template list SHALL offer "copy". It SHALL open `/event-templates/new` filled with all values of the template. Nothing SHALL be saved until the user saves the form.

#### Scenario: Copy a template
- **GIVEN** the template "Laser cutter introduction"
- **WHEN** the user chooses "copy", changes the name to "Laser cutter refresher" and saves
- **THEN** both templates exist

### Requirement: Save an event as template
For holders of "Manage event templates" the event page SHALL offer "Save as template". It SHALL open `/event-templates/new` filled with the event's values and its duration, without registrations and with "Fixed fields" off. Nothing SHALL be saved until the user saves the form.

#### Scenario: Template from an event
- **GIVEN** an event "Laser cutter introduction" Monday 09:45–11:15 with the question "I passed the online quiz"
- **WHEN** the user chooses "Save as template" and saves
- **THEN** a template "Laser cutter introduction" with duration 1:30 and the same question exists

### Requirement: New event from a template
If templates exist, "New event" SHALL offer to start empty or from a template, listing the templates by name. Choosing a template SHALL open the event form filled from it (see event-templates, "Create an event from a template") with an empty start.

#### Scenario: Choose a template
- **GIVEN** the template "Laser cutter introduction" with duration 1:30
- **WHEN** the user chooses "New event", selects "Laser cutter introduction" and sets the start to Thursday 09:45
- **THEN** the form shows the end Thursday 11:15

### Requirement: Fixed fields in the event form
For an event with fixed fields, the event form SHALL show all fields except the start read-only to users without "Manage event templates", with the note "Fields are fixed by the template". The end SHALL follow the start.

#### Scenario: Fixed form
- **GIVEN** a user who holds only "Manage events"
- **WHEN** the user opens the form of an event with fixed fields
- **THEN** only start date and start time can be changed

### Requirement: Localized event template pages
All texts of the event template pages SHALL be available in English and German.

#### Scenario: German page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/event-templates`
- **THEN** all labels are German
