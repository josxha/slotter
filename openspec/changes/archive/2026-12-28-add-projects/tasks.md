## 1. Shared formatted text

- [x] 1.1 Reuse `WikiContentEditor` and `WikiHtml` for project content; verified by `ProjectServiceTests` (sanitized content) and `ProjectPagesTests`

## 2. Domain and data

- [x] 2.1 Add `Project`, `ProjectItem`, `ProjectMember`, `ProjectVersion`, visibility enum and `ProjectRules` (read, edit, projects without members, validation of project and items); verified by `ProjectRulesTests`
- [x] 2.2 Add DbContext mappings and the EF Core migration `AddProjects`; verified by a full `dotnet test Slotter.Tests` run
- [x] 2.3 Add permissions `CreateProjects`, `ModerateProjects` in category `Projects` with resx keys; verified by `RoleRulesTests` and the access-control fixture
- [x] 2.4 Add `ProjectService`: create, rebuild, update with revision check and versions, restore, delete, add/remove/leave member, search with "only mine", rebuilds and original; event recording; verified by `ProjectServiceTests`
- [x] 2.5 Cover account deletion and projects without members (`ProjectDeletionParticipant`, only moderators change memberless pages); verified by `ProjectServiceTests` (shared project kept, sole member deleted keeps the page, last member leaves)

## 3. UI

- [x] 3.1 Add `/projects` list with search, "Only my projects", rebuild mark and "New project"; verified by `ProjectPagesTests` (bUnit)
- [x] 3.2 Add `/projects/{id}` page with members, bill of materials, original, rebuilds, actions and delete confirmation; verified by `ProjectPagesTests`
- [x] 3.3 Add form for new, edit and rebuild with `WikiContentEditor` and the bill of materials (add, edit, move, remove items); verified by `ProjectPagesTests`
- [x] 3.4 Add `/projects/{id}/history` with version view and restore confirmation; verified by `ProjectPagesTests`
- [x] 3.5 Add member management (user field, remove with confirmation, leave); verified by `ProjectPagesTests`
- [x] 3.6 Add the navigation entry and resx strings (en, de); verified by `ProjectPagesTests` and the German-labels scenario

## 4. Backups

- [x] 4.1 Add backup section `Projects` with dependency on users, bump the format version, add the format fixture; verified by `BackupServiceTests` and the backup format tests

## 5. Acceptance tests

- [x] 5.1 Bind the steps of the `projects`, `projects-ui` and changed `backups` scenarios and list them in `covered-scenarios.txt`; verified by running only these scenarios locally

## 6. Documentation

- [x] 6.1 Add `docs/features/projects.md` with screenshots, update README, `docs/index.md`, `docs/features/index.md`, `docs/features/backups.md`, `docs/get-started/backups.md` and the data inventory in `docs/get-started/privacy.md`; add a decision for projects; verified by the strict docs build

## 7. Feedback: list grid, member filter, members in the form

- [x] 7.1 Add the member filter to `ProjectService.SearchAsync` and save member changes with `SaveAsync`; verified by `ProjectServiceTests`
- [x] 7.2 Show the list as a card grid with a member filter; verified by `ProjectPagesTests`
- [x] 7.3 Show members and the original at the top of the project page, rebuilds at the bottom, no member actions; verified by `ProjectPagesTests`
- [x] 7.4 Move member management into the project form (chips, user field, confirmation when removing yourself or the last member); verified by `ProjectPagesTests`
- [x] 7.5 Update acceptance steps, docs and screenshots; verified by the changed scenarios and the strict docs build

## 8. Feedback: content template

- [x] 8.1 Prefill the content of a new project with a template in the user's language (resx `Project_ContentTemplate`, en and de); verified by `ProjectPagesTests`
- [x] 8.2 Bind the scenario "Template for a new project" and update the docs

## Workflow follow-up

- Draft PR with screenshots, AI review, the person tries it, archive, ready.
