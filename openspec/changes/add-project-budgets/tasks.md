# Tasks

## 1. Model and permissions

- [x] 1.1 Add `Project`, `ProjectMember`, `ProjectChange`, the `ProjectId`/`ProjectPurpose` columns on bookings and registrations and `ProjectId` on payments with an EF Core migration; verify with `dotnet test Slotter.Tests` (full run, model change)
- [x] 1.2 Add permissions `CreateProjects`, `ManageProjects`, `AllowProjectOverdrafts`, category `Projects`, policy `CreateOrManageProjects` and resx keys (en, de); verify `PermissionsTests` and the permission catalog scenario

## 2. Projects domain and service

- [x] 2.1 Add `ProjectBudget` rules (availability by owner/member and period, used/reserved/remaining budget, overdraft, selectable sources) and verify with `ProjectBudgetTests`
- [x] 2.2 Add `ProjectService` (create, change, delete, view, list, charges with user/time filter, history, event log entries `project created/changed/deleted`) and verify with `ProjectServiceTests`
- [x] 2.3 Add `ProjectDeletionParticipant` and verify in `ProjectServiceTests`

## 3. Charging bookings and registrations

- [x] 3.1 Charge bookings on create and change (budget check in the saving transaction, history field for project and purpose, `Paid` payment row via the project, `NotPaid` when the charge is removed); verify in `ProjectServiceTests` incl. a concurrent-charge test
- [x] 3.2 Charge registrations, reserve on waiting-list entries, charge on promotion, release when waiting ends, replace the charge on registering again, block the payment mark for charged registrations; verify in `ProjectServiceTests`

- [x] 3.3 Events on a project: `Event.ProjectId` (migration), availability for the responsible user, priced and charged event bookings, release on removal or cancellation, income in the balance; verify in `ProjectServiceTests`
- [x] 3.4 Charges need the whole booking or event within the period, start to end (`ProjectSpan`), on create, change and in the payment choices; verify in `ProjectBudgetTests` and the scenario "Booking runs past the last day"
- [x] 3.5 Purpose setting per project (`ProjectPurposeMode`: required, optional, none) in the model, form, history, backup and payment choices; verify in `ProjectServiceTests`, `ProjectPagesTests` and the scenarios "Optional purpose left empty" and "Project without purpose"

## 4. UI

- [x] 4.1 Project pages `/projects`, `/projects/new`, `/projects/{id}`, `/projects/{id}/edit` and the nav entry; verify with bUnit `ProjectPagesTests`
- [x] 4.2 "Payment" and "Purpose" on the booking page (projects without enough budget disabled) and edit form, "paid via" on details and lists, filter "paid via a project"; verify with bUnit in `ProjectPagesTests`
- [x] 4.3 "Payment" on the event page, "reserved" while waiting, "paid via" in the participant list; verify with bUnit in `ProjectPagesTests`

- [x] 4.4 Project field in the event form, project on the event page, event bookings and income on the project page; verify with bUnit in `ProjectPagesTests`

## 5. Backups

- [x] 5.1 Add backup section `projects`, dependencies and format version; verify with `BackupServiceTests` (round trip with projects) and `BackupFormatTests` (format version 14)

## 6. Acceptance tests and docs

- [x] 6.1 Bind the steps of the new `projects` scenarios in `Steps/Service/ProjectSteps.cs` and list them in `covered-scenarios.txt`; `projects-ui` and the UI deltas are covered by bUnit tests and stay unbound except scenarios that existing steps cover; run only these scenarios locally
- [x] 6.2 Add `docs/features/projects.md` with screenshots, update README feature list, `docs/index.md` cards, `docs/features/index.md`, the data inventory in `docs/get-started/privacy.md` and backup sections in `docs/get-started/backups.md`; verify `zensical build --strict`
- [x] 6.3 Add decision log entry for charges as columns with a computed used budget; verify the format of `docs/development/decisions.md`

## Workflow follow-up

- Draft pull request with screenshots, AI review, the person tries it and confirms.
- Archive the change (`/openspec-archive-change`), point spec links in `docs/features/projects.md` to `openspec/specs/`, mark the pull request ready.
