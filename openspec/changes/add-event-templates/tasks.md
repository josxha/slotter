# Tasks

## 1. Data model and permission

- [x] 1.1 Add `EventTemplate` entities, EF configuration and migration `AddEventTemplates`; verify with `dotnet test Slotter.Tests` in full (migration change)
- [x] 1.2 Add `Permissions.ManageEventTemplates` to `All` and category "Resources" with resx (en, de); verify `RoleRulesTests`

## 2. Template service

- [x] 2.1 Extract period-free event field checks into `EventService.ValidateFields`; verify existing `EventServiceTests` stay green
- [x] 2.2 Add `EventTemplateService` (list, get, save, copy source, from event, delete) with permission and completion role checks; verify `EventTemplateServiceTests` for "Event template data", "Template checks", "Delete an event template"
- [x] 2.3 Record "event template created/changed/deleted" through `IEventRecorder` with resx templates; verify in `EventTemplateServiceTests`
- [x] 2.4 Remove templates' references on resource, role and account deletion (database foreign keys: cascade for resources and roles, set null for accounts); verify tests for "Templates of deleted resources, roles and accounts"

## 3. UI

- [x] 3.1 Pages `/events/templates`, `/events/templates/new`, `/events/templates/{id}/edit` (list, search, form, copy, delete) and the link from the view "Manage" of `/events`; verify bUnit tests `EventTemplatePagesTests`
- [x] 3.2 "Save as template" on the event page; "New event" dialog with template cards and search; event form filled from `?template=` (end from duration, default responsible); verify bUnit tests in `EventTemplatePagesTests`, including the completion role and resource rejections of "Create an event from a template"
- [x] 3.3 All new strings in `AppStrings.resx` and `AppStrings.de.resx`; verify the German page scenario

## 4. Backups

- [x] 4.1 Add template tables to the events section, format version 5; verify the acceptance scenario "Event templates in the events section" (round trip) and `BackupFormatTests` (version 4 rows pass)

## 5. Acceptance tests and docs

- [x] 5.1 Bind the steps of the new and changed scenarios and list them in `covered-scenarios.txt`; verify by running only these scenarios locally
- [x] 5.2 Update `docs/features/events.md` (templates, screenshot) and `docs/get-started/privacy.md` (responsible user in templates); verify `zensical build --strict`
- [x] 5.3 Screenshots of the template list, template form and event form from a template for the pull request description

## Workflow follow-up

- Draft pull request, AI review, the person tries and confirms, archive (`/openspec-archive-change`) with spec links in docs updated to `openspec/specs/`, ready.
