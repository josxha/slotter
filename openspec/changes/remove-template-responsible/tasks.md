## 1. Data and backup

- [ ] 1.1 Remove `ResponsibleUserId` from `EventTemplate` and its FK in `ApplicationDbContext`; add migration `RemoveEventTemplateResponsible`; verified by `dotnet test Slotter.Tests` (full run, model change).
- [ ] 1.2 Backup format 10 with an upgrade from 9 that drops `ResponsibleUserId` from `EventTemplates` rows; add a `backup-format-v10.json` fixture as the existing versions do; verified by the backup format tests.

## 2. Service

- [ ] 2.1 `EventTemplateInput`/`EventTemplateSummary` without responsible user; `NewEvent` always uses the creating user; save checks completion roles only against the saver; verified by `EventTemplateServiceTests` (new event gets creator, template with completion roles saves without responsible).

## 3. UI

- [ ] 3.1 Template form without responsible field (`EventFormFields.ShowResponsible`); "Save as template" and copy carry no responsible user; remove unused resx keys (`EventTemplate_ResponsibleHelp`); verified by `EventTemplatePagesTests` and `EventEditPageTests`.

## 4. Acceptance tests and docs

- [ ] 4.1 Update step bindings for the changed scenario "Next introduction" (no "and no responsible user"); run the changed event-templates and event-template-management-ui scenarios locally.
- [ ] 4.2 Update `docs/features/events.md` (template without responsible user; creator is responsible) and spec links to this change; check `docs/get-started/privacy.md` for the removed reference; replace the template form screenshot if it shows the field.
