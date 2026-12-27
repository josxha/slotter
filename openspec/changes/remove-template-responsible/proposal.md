## Why

An event created from a template takes the template's responsible user. The person who creates an event usually runs it, and a template is reused by several organizers, so a fixed responsible user in the template is wrong for most events and easy to overlook.

## What Changes

- Event templates no longer have a responsible user. The template form drops the field.
- An event created from a template always starts with the creating user as responsible user. The user can still change it before saving.
- "Save as template" no longer takes the event's responsible user.
- Template checks no longer check a responsible user; completion roles are still checked against the user who saves the template.
- Deleting an account no longer touches templates.
- Existing templates lose their stored responsible user. **BREAKING** for backups: the responsible user of templates in older backups is ignored on restore.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `event-templates`: template data without responsible user; event from a template starts with the creating user as responsible; template checks and account deletion without responsible user.
- `event-template-management-ui`: template form without responsible user.

## Impact

- `Slotter/Events/EventTemplateService.cs`, `EventTemplateEntities.cs`, `ApplicationDbContext` (column and foreign key removed), new migration.
- `Slotter/Components/Pages/Events/EventTemplateEdit.razor`, `EventFormFields.razor` (responsible field optional per form), "Save as template" on the event page.
- Backup format: new version that drops the column from template records.
- Tests in `Slotter.Tests` (template service, template pages, backups) and acceptance steps for changed scenarios.
- `docs/features/events.md`.
