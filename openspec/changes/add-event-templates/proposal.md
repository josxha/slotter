## Why

Recurring events such as introductions are created again and again with the same data. Copying an old event works, but every field stays editable, so events drift apart, and organizers have to find a suitable event first (issue #58).

## What Changes

- Event templates hold the data of an event without a date: name, description, duration, places, fee, optional responsible user, used and blocked resources with instances, registration settings, completion roles and questions.
- A template can fix its fields: events created from it then only take a start; the end follows from the duration.
- New permission "Manage event templates" for creating, changing, copying and deleting templates. Creating events from templates needs "Manage events" only.
- New page `/event-templates` (list, form, copy, delete) and "Save as template" on the event page.
- "New event" offers the templates; the event form is filled from the chosen template.
- An event created from a template with fixed fields keeps them fixed: holders of "Manage events" without "Manage event templates" change only its start.
- Completion roles taken unchanged from a template are checked against the user who saved the template, not the user who creates the event. The responsible user must still hold them.
- Deleting a resource, role or account removes it from templates; templates never block a deletion.
- Templates are part of the backup section "events".

## Capabilities

### New Capabilities

- `event-templates`: template data, permission, fixed fields, creating events from templates, effects of deletions, event log entries.
- `event-template-management-ui`: template pages, navigation entry, "Save as template", choosing a template for a new event, fixed fields in the event form.

### Modified Capabilities

- `events`: "Change an event" respects fields fixed by a template.
- `event-registration`: "Completion role" checks roles taken from a template against the template.
- `backups`: "Backup sections" lists event templates in the events section.

## Impact

- Data model: new tables for templates with their resources, roles and questions; events get a flag for fixed fields. EF Core migration; backup format version 5 with an upgrade step.
- `Permissions` (new permission, category "Resources"), `NavMenu`, new `EventTemplateService`, `EventService` (create from template, fixed fields, completion role check), `RoleService`/resource and user deletion, `EventEdit.razor`, new template pages, resx (en, de), event log types.
- Unit tests, acceptance step bindings, `covered-scenarios.txt`.
- Docs: `docs/features/events.md`, `docs/get-started/privacy.md` (responsible user in templates), README/feature table only if templates are listed as a feature of their own (no: part of events).
