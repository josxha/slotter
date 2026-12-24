## Context

Events are saved through `EventService.SaveAsync(actor, id, changedAt, EventInput)`, which validates fields, completion roles, availability and conflicts in one transaction. The form `EventEdit.razor` already fills itself from another event (`?copy=`). Completion roles, registration roles and questions are child tables of `Events`. Backups export tables per section (`BackupTableModel`), format version 5.

## Goals / Non-Goals

**Goals:**
- Reuse the event validation for templates instead of a second rule set.
- Creating an event from a template is form prefill only; the server saves it like any new event.

**Non-Goals:**
- A default start time or weekday in templates.
- Fixing fields of events created from a template.
- Linking events to their template after creation (no propagation, no "created from" display).

## Decisions

### Separate tables for templates
`EventTemplates` with `EventTemplateResources`, `EventTemplateRegistrationRoles`, `EventTemplateCompletionRoles`, `EventTemplateQuestions`, mirroring the event tables. Duration stored as minutes.
Alternative: an `Events` row with status "template". Rejected: every event query, the calendar, bookings and blocks would have to exclude it, and templates have no period.

### Shared field validation
Extract the period-free field checks of `EventService` (name, description, places, fee, resources and instances, registration settings, questions) into `EventService.ValidateFields` and the completion role checks into `CompletionRoleProblemsAsync`, used by `EventService` and `EventTemplateService`. Template saving skips start, booking rules of used resources, availability and conflicts. Changing a template checks only added completion roles against the saver, like an event.

### Events from templates are prefilled forms
`/events/new?template={id}` fills the event form from the template like `?copy=` does from an event: end = start + duration, empty responsible user = current user. `EventService.SaveAsync` gets no template parameter, so completion roles, responsible user and resource use are checked as for every new event.
Alternative: a server-side "create from template" operation. Rejected: no rule differs from a normal create.

### Choosing a template

"New event" opens a dialog with one card for an empty event and one card per template (name, duration, resources) and a search field. A dropdown menu does not show details and becomes long with many templates. Each card is a link to `events/new` or `events/new?template=<id>`.

### Deletions
Resource deletion, role deletion and the user deletion participant remove the references from template child tables (`ON DELETE CASCADE` for resources and roles, `SET NULL` for the responsible user). No event log entry per template.

### Backups
Template tables join the events section. Format version 6 so older Slotter versions reject backups with templates; the upgrade from version 5 passes rows unchanged, old backups contain no templates.

### Permission and navigation
`Permissions.ManageEventTemplates` in category "Resources", resx `Permission_ManageEventTemplates(_Description)`, no nav entry: the templates belong to events, so the view "Manage" of `/events` links to `/events/templates`. Pages reached from their parent page need no nav entry (`AGENTS.md`). The role migration grants nothing automatically: no existing role is changed, administrators hold all permissions.

## Risks / Trade-offs

- [A template's completion roles are held by its saver but not by an organizer] → The event save rejects them at the completion roles; the organizer removes them or asks a role holder.
- [Template references a resource whose instances were reduced] → Event save reports it like any invalid event; template save checks instances too.

## Migration Plan

EF Core migration adds the template tables. No data changes. Rollback by restoring the pre-update database backup.
