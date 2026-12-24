# Tasks

## 1. Data model and permission

- [ ] 1.1 Add `EventTemplate` entities and `Event.FieldsFixed`, EF configuration and migration `AddEventTemplates`; verify with `dotnet test Slotter.Tests` in full (migration change)
- [ ] 1.2 Add `Permissions.ManageEventTemplates` to `All` and category "Resources" with resx (en, de); verify `PermissionsTests`

## 2. Template service

- [ ] 2.1 Extract period-free event field checks into a shared validator; verify existing `EventServiceTests` stay green
- [ ] 2.2 Add `EventTemplateService` (list, get, save, copy source, from event, delete) with permission and completion role checks; verify `EventTemplateServiceTests` for "Event template data", "Template checks", "Delete an event template"
- [ ] 2.3 Record "event template created/changed/deleted" through `IEventRecorder` with resx templates; verify in `EventTemplateServiceTests`
- [ ] 2.4 Remove templates' references on resource, role and account deletion (`IUserDeletionParticipant`); verify tests for "Templates of deleted resources, roles and accounts"

## 3. Events from templates

- [ ] 3.1 `EventService`: create from `TemplateId` (end from duration, default responsible, fixed fields, completion roles from template); verify `EventServiceTests` for "Create an event from a template", "Fixed fields" and "Completion role from a template"
- [ ] 3.2 `EventService`: reject changes of fixed fields by users without "Manage event templates"; verify the "Fixed fields" and "Change an event" tests

## 4. UI

- [ ] 4.1 Pages `/event-templates`, `/event-templates/new`, `/event-templates/{id}/edit` (list, search, form, copy, delete) and nav entry; verify bUnit tests `EventTemplateListTests`, `EventTemplateEditTests`
- [ ] 4.2 "Save as template" on the event page; "New event" menu with templates; event form filled from `?template=`, fixed fields read-only with note; verify bUnit tests in `EventEditTests` and `EventPageTests`
- [ ] 4.3 All new strings in `AppStrings.resx` and `AppStrings.de.resx`; verify the German page scenario

## 5. Backups

- [ ] 5.1 Add template tables to the events section, format version 5 with `BackupUpgradeV4`; verify `BackupServiceTests` round trip with a template and upgrade of a version 4 backup

## 6. Acceptance tests and docs

- [ ] 6.1 Bind the steps of the new and changed scenarios and list them in `covered-scenarios.txt`; verify by running only these scenarios locally
- [ ] 6.2 Update `docs/features/events.md` (templates, screenshot) and `docs/get-started/privacy.md` (responsible user in templates); verify `zensical build --strict`
- [ ] 6.3 Screenshots of the template list, template form and event form from a template for the pull request description

## Workflow follow-up

- Draft pull request, AI review, the person tries and confirms, archive (`/openspec-archive-change`) with spec links in docs updated to `openspec/specs/`, ready.
