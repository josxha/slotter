## Context

Events are saved through `EventService.SaveAsync(actor, id, changedAt, EventInput)`, which validates fields, completion roles, availability and conflicts in one transaction. The form `EventEdit.razor` already fills itself from another event (`?copy=`). Completion roles, registration roles and questions are child tables of `Events`. Backups export tables per section (`BackupTableModel`), format version 4.

## Goals / Non-Goals

**Goals:**
- Reuse the event validation for templates instead of a second rule set.
- Keep the fixed-fields check on the server, not only in the form.

**Non-Goals:**
- A default start time or weekday in templates.
- Fixing single fields; "fixed fields" is one switch for all fields but the start.
- Linking events to their template after creation (no propagation, no "created from" display).

## Decisions

### Separate tables for templates
`EventTemplates` with `EventTemplateResources`, `EventTemplateRegistrationRoles`, `EventTemplateCompletionRoles`, `EventTemplateQuestions`, mirroring the event tables. Duration stored as minutes.
Alternative: an `Events` row with status "template". Rejected: every event query, the calendar, bookings and blocks would have to exclude it, and templates have no period.

### Shared field validation
Extract the period-free checks of `EventService` (name, description, places, fee, resources and instances, registration settings, questions, completion roles) into a validator used by `EventService` and `EventTemplateService`. Template saving skips start, availability and conflicts.

### Fixed fields on the event
`Events.FieldsFixed` (bool). `EventInput` gets an optional `TemplateId`. On create with a template that has fixed fields, the service loads the template, compares every field except start and end with it, sets the end from the duration and sets `FieldsFixed`. On change of a fixed event by a user without "Manage event templates", the service compares the input with the stored event instead. A mismatch returns `EventProblemCode.FieldsFixed` with the names of the differing fields.
Alternative: keep `TemplateId` on the event and compare with the template on each change. Rejected: a changed or deleted template would change what may be edited.

### Completion roles from a template
On create with `TemplateId`, completion roles equal to the template's are treated like roles the event already has: only checked against the responsible user. The template saver was checked when the template was saved. Without `TemplateId`, or for added roles, the existing check applies.

### Deletions
Resource deletion, role deletion and the user deletion participant remove the references from template child tables (`ON DELETE CASCADE` for resources and roles, `SET NULL` for the responsible user). No event log entry per template.

### Backups
Template tables join the events section. Format version 5; `BackupUpgradeV4` adds `FieldsFixed = false` to old event records. Old backups simply contain no templates.

### Permission and navigation
`Permissions.ManageEventTemplates` in category "Resources", resx `Permission_ManageEventTemplates(_Description)`, nav entry under "Resources". The role migration grants nothing automatically: no existing role is changed, administrators hold all permissions.

## Risks / Trade-offs

- [The form and the server disagree on what counts as unchanged (e.g. trimmed text, question order)] → Compare normalized values from the shared validator; unit tests per field.
- [Template references a resource whose instances were reduced] → Event save reports it like any invalid event; template save checks instances too.

## Migration Plan

EF Core migration adds the tables and `Events.FieldsFixed` (default false). No data changes. Rollback by restoring the pre-update database backup.
