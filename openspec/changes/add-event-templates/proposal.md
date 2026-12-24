## Why

Recurring events such as introductions are created again and again with the same data. Copying an old event works, but organizers have to find a suitable event first, and old events carry outdated data (issue #58).

## What Changes

- Event templates hold the data of an event without a date: name, description, duration, places, fee, optional responsible user, used and blocked resources with instances, registration settings, completion roles and questions.
- New permission "Manage event templates" for creating, changing, copying and deleting templates. Every holder of "Manage events" uses all templates.
- New page `/events/templates` (list, form, copy, delete) and "Save as template" on the event page.
- "New event" offers the templates; the event form is filled from the chosen template and every field stays editable.
- An event from a template is checked like any new event: the creating user and the responsible user must hold its completion roles, and the responsible user must be allowed to book its used resources.
- Deleting a resource, role or account removes it from templates; templates never block a deletion.
- Templates are part of the backup section "events".

## Capabilities

### New Capabilities

- `event-templates`: template data, permission, checks, creating events from templates, effects of deletions, event log entries.
- `event-template-management-ui`: template pages under events (no navigation entry), "Save as template", choosing a template for a new event.

### Modified Capabilities

- `backups`: "Backup sections" lists event templates in the events section.

## Impact

- Data model: new tables for templates with their resources, roles and questions. EF Core migration; backup format version 5.
- `Permissions` (new permission, category "Resources"), `EventsPage` (link to the templates), new `EventTemplateService`, `EventService` (shared field checks), `RoleService`/resource and user deletion, `EventEdit.razor`, new template pages, resx (en, de), event log types.
- Unit tests, acceptance step bindings, `covered-scenarios.txt`.
- Docs: `docs/features/events.md`, `docs/get-started/privacy.md` (responsible user in templates), README/feature table only if templates are listed as a feature of their own (no: part of events).
