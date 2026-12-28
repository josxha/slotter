## 1. Shared formatted text

- [ ] 1.1 Rename `WikiContentEditor`/`WikiHtml` to `FormattedTextEditor`/`FormattedHtml` and use them in the wiki; verified by the existing wiki tests (`WikiHtmlTests` → `FormattedHtmlTests`, `WikiPagesTests`) passing

## 2. Domain and data

- [ ] 2.1 Add `Project`, `ProjectItem`, `ProjectMember`, `ProjectVersion`, visibility enum and `ProjectRules` (read, edit, projects without members, validation of project and items); verified by `ProjectRulesTests`
- [ ] 2.2 Add DbContext mappings and the EF Core migration `AddProjects`; verified by a full `dotnet test Slotter.Tests` run
- [ ] 2.3 Add permissions `CreateProjects`, `ModerateProjects` in category `Projects` with resx keys; verified by `RoleRulesTests` and the access-control fixture
- [ ] 2.4 Add `ProjectService`: create, rebuild, update with revision check and versions, restore, delete, add/remove/leave member, search with "only mine", rebuilds and original; event recording; verified by `ProjectServiceTests`
- [ ] 2.5 Cover account deletion and projects without members (cascade on memberships, only moderators change memberless pages); verified by `ProjectServiceTests` (shared project kept, sole member deleted keeps the page, last member leaves)

## 3. UI

- [ ] 3.1 Add `/projects` list with search, "Only my projects", rebuild mark and "New project"; verified by `ProjectPagesTests` (bUnit)
- [ ] 3.2 Add `/projects/{id}` page with members, bill of materials, original, rebuilds, actions and delete confirmation; verified by `ProjectPagesTests`
- [ ] 3.3 Add form for new, edit and rebuild with `FormattedTextEditor` and the bill of materials (add, edit, move, remove items); verified by `ProjectPagesTests`
- [ ] 3.4 Add `/projects/{id}/history` with version view and restore confirmation; verified by `ProjectPagesTests`
- [ ] 3.5 Add member management (user field, remove with confirmation, leave); verified by `ProjectPagesTests`
- [ ] 3.6 Add the navigation entry and resx strings (en, de); verified by `ProjectPagesTests` and the German-labels scenario

## 4. Backups

- [ ] 4.1 Add backup section `Projects` with dependency on users, bump the format version, add the format fixture; verified by `BackupServiceTests` and the backup format tests

## 5. Acceptance tests

- [ ] 5.1 Bind the steps of the `projects`, `projects-ui` and changed `backups` scenarios and list them in `covered-scenarios.txt`; verified by running only these scenarios locally

## 6. Documentation

- [ ] 6.1 Add `docs/features/projects.md` with screenshots, update README, `docs/index.md`, `docs/features/index.md`, `docs/features/backups.md`, `docs/get-started/backups.md` and the data inventory in `docs/get-started/privacy.md`; add a decision for the shared formatted-text components; verified by the strict docs build

## Workflow follow-up

- Merge PR #218 (`add-wiki`) first and rebase.
- Draft PR with screenshots, AI review, the person tries it, archive, ready.
