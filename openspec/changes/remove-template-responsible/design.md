## Context

`EventTemplate.ResponsibleUserId` (nullable, FK to accounts, `SetNull` on delete) is stored, checked on save (active account holding all completion roles), shown in the template form and used by `EventTemplateSummary.NewEvent` with the creating user as fallback. Templates are part of the backup section "Events" (format version 9).

## Goals / Non-Goals

**Goals:** remove the responsible user from templates end to end (model, service, form, backup) so no stale value remains.

**Non-Goals:** changes to the event form or to who may be responsible for an event.

## Decisions

- **Drop the column instead of ignoring it.** Keeping an unused column would leave data that no rule reads and that backups keep carrying. Alternative: keep the field and only stop copying it; rejected because the template form would offer a field without effect.
- **Migration drops `EventTemplates.ResponsibleUserId`** with its index and foreign key through EF Core operations. Stored values are lost; they have no meaning any more.
- **Next backup format version** (10 unless PR 210 or 202 merges first, then the one after). `RemoveTemplateResponsibleUpgrade` (from the then current version) removes `ResponsibleUserId` from `EventTemplates` rows, so older backups restore. Keeps the restore strict about unknown columns.
- **Event form fields.** The template form hides the responsible field: `EventFormFields` gets `ShowResponsible` (default true) instead of `ResponsibleRequired`/`ResponsibleHelp`, which only the template form used. `EventFormModel` keeps `Responsible` for events.
- **New event.** `EventTemplateSummary.NewEvent(start, creatorId)` always sets the creator as responsible; the people lookup for templates goes away.
- **Template checks.** `CompletionRoleProblemsAsync` is called with no responsible user, so only roles added by the save are checked against the saver.

## Risks / Trade-offs

- [Organizers relied on a preset responsible user] → They change the responsible user in the event form before saving, as the spec allows.
- [Restoring a version 10 backup into an older Slotter] → Already refused by the format version check.
