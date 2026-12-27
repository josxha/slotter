# Tasks

## 1. Model and permissions

- [x] 1.1 Add `Budget`, `BudgetMember`, `BudgetChange`, the `BudgetId`/`BudgetPurpose` columns on bookings and registrations and `BudgetId` on payments with an EF Core migration; verify with `dotnet test Slotter.Tests` (full run, model change)
- [x] 1.2 Add permissions `CreateBudgets`, `ManageBudgets`, `AllowBudgetOverdrafts`, category `Budgets`, policy `CreateOrManageBudgets` and resx keys (en, de); verify `PermissionsTests` and the permission catalog scenario

## 2. Budgets domain and service

- [x] 2.1 Add `BudgetRules` rules (availability by owner/member and period, used/reserved/remaining amount, overdraft, selectable sources) and verify with `BudgetRulesTests`
- [x] 2.2 Add `BudgetService` (create, change, delete, view, list, charges with user/time filter, history, event log entries `budget created/changed/deleted`) and verify with `BudgetServiceTests`
- [x] 2.3 Add `BudgetDeletionParticipant` and verify in `BudgetServiceTests`

## 3. Charging bookings and registrations

- [x] 3.1 Charge bookings on create and change (budget check in the saving transaction, history field for budget and purpose, `Paid` payment row via the budget, `NotPaid` when the charge is removed); verify in `BudgetServiceTests` incl. a concurrent-charge test
- [x] 3.2 Charge registrations, reserve on waiting-list entries, charge on promotion, release when waiting ends, replace the charge on registering again, block the payment mark for charged registrations; verify in `BudgetServiceTests`

- [x] 3.3 Events on a budget: `Event.BudgetId` (migration), availability for the responsible user, priced and charged event bookings, release on removal or cancellation, income in the balance; verify in `BudgetServiceTests`
- [x] 3.4 Charges need the whole booking or event within the period, start to end (`BudgetSpan`), on create, change and in the payment choices; verify in `BudgetRulesTests` and the scenario "Booking runs past the last day"
- [x] 3.5 Purpose setting per budget (`BudgetPurposeMode`: required, optional, none) in the model, form, history, backup and payment choices; verify in `BudgetServiceTests`, `BudgetPagesTests` and the scenarios "Optional purpose left empty" and "Budget without purpose"
- [x] 3.6 Name the feature "budgets" (capabilities, code, tables, URLs, permissions, texts) and the money field "amount"; verify with the full unit suite and the `budgets` scenarios

## 4. UI

- [x] 4.1 Budget pages `/budgets`, `/budgets/new`, `/budgets/{id}`, `/budgets/{id}/edit` and the nav entry; verify with bUnit `BudgetPagesTests`
- [x] 4.2 "Payment" and "Purpose" on the booking page (budgets with too little left disabled) and edit form, "paid via" on details and lists, filter "paid via a budget"; verify with bUnit in `BudgetPagesTests`
- [x] 4.3 "Payment" on the event page, "reserved" while waiting, "paid via" in the participant list; verify with bUnit in `BudgetPagesTests`

- [x] 4.4 Budget field in the event form, budget on the event page, event bookings and income on the budget page; verify with bUnit in `BudgetPagesTests`

## 5. Backups

- [x] 5.1 Add backup section `budgets`, dependencies and format version; verify with `BackupServiceTests` (round trip with budgets) and `BackupFormatTests` (format version 14)

## 6. Acceptance tests and docs

- [x] 6.1 Bind the steps of the new `budgets` scenarios in `Steps/Service/BudgetSteps.cs` and list them in `covered-scenarios.txt`; `budgets-ui` and the UI deltas are covered by bUnit tests and stay unbound except scenarios that existing steps cover; run only these scenarios locally
- [x] 6.2 Add `docs/features/budgets.md` with screenshots, update README feature list, `docs/index.md` cards, `docs/features/index.md`, the data inventory in `docs/get-started/privacy.md` and backup sections in `docs/get-started/backups.md`; verify `zensical build --strict`
- [x] 6.3 Add decision log entry for charges as columns with a computed used amount; verify the format of `docs/development/decisions.md`

## Workflow follow-up

- Draft pull request with screenshots, AI review, the person tries it and confirms.
- Archive the change (`/openspec-archive-change`), point spec links in `docs/features/budgets.md` to `openspec/specs/`, mark the pull request ready.
