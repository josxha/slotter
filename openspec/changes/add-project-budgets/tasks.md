# Tasks

## 1. Model and permissions

- [ ] 1.1 Add `Project`, `ProjectMember`, `ProjectHistoryEntry` and the `ProjectId`/`ProjectPurpose` columns on bookings and registrations with an EF Core migration; verify with `dotnet test Slotter.Tests` (full run, model change)
- [ ] 1.2 Add permissions `CreateProjects`, `ManageProjects`, `AllowProjectOverdrafts`, category `Projects`, policy `CreateOrManageProjects` and resx keys (en, de); verify `PermissionsTests` and the permission catalog scenario

## 2. Projects domain and service

- [ ] 2.1 Add `ProjectBudget` rules (availability by owner/member and period, remaining budget, overdraft) and verify with `ProjectBudgetTests`
- [ ] 2.2 Add `ProjectService` (create, change, delete, view, list, charges with user/time filter, history, event log entries `project created/changed/deleted`) and verify with `ProjectServiceTests`
- [ ] 2.3 Add `ProjectDeletionParticipant` and verify with `ProjectDeletionParticipantTests`

## 3. Charging bookings and registrations

- [ ] 3.1 Charge bookings on create and change (budget check in the saving transaction, history field for project and purpose, no payment status for charged bookings); verify with `BookingServiceTests` incl. a concurrent-charge test
- [ ] 3.2 Charge registrations and waiting-list entries, replace the charge on registering again, block the payment mark for charged registrations; verify with `EventRegistrationServiceTests`

## 4. UI

- [ ] 4.1 Project pages `/projects`, `/projects/new`, `/projects/{id}`, `/projects/{id}/edit` and the nav entry; verify with bUnit `ProjectPagesTests`
- [ ] 4.2 "Charge to project" and "Purpose" on the booking page, edit form, details page and the payment filter of "All bookings"; verify with bUnit booking page tests
- [ ] 4.3 "Charge to project" on the event page and the participant list; verify with bUnit event page tests

## 5. Backups

- [ ] 5.1 Add backup section `projects`, dependencies and format version; verify with `BackupServiceTests` (round trip with projects, old backup restores)

## 6. Acceptance tests and docs

- [ ] 6.1 Bind the steps of the new scenarios (`Steps/Service/ProjectSteps.cs` for `projects`, browser steps for `projects-ui` and the UI deltas), list them in `covered-scenarios.txt`; run only these scenarios locally
- [ ] 6.2 Add `docs/features/projects.md` with screenshots, update README feature list, `docs/index.md` cards, `docs/features/index.md`, the data inventory in `docs/get-started/privacy.md` and backup sections in `docs/get-started/backups.md`; verify `zensical build --strict`
- [ ] 6.3 Add decision log entry for charges as columns with a computed used budget; verify the format of `docs/development/decisions.md`

## Workflow follow-up

- Draft pull request with screenshots, AI review, the person tries it and confirms.
- Archive the change (`/openspec-archive-change`), point spec links in `docs/features/projects.md` to `openspec/specs/`, mark the pull request ready.
