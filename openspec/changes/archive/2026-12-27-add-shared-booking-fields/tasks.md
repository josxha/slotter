## 1. Data model and migration

- [x] 1.1 Add `BookingFieldAssignment`, remove owner, position and required from `BookingField`, update `ApplicationDbContext`; verify the model builds and `dotnet ef migrations has-pending-model-changes` is clean after 1.2
- [x] 1.2 Write migration `SharedBookingFields` (assignments from old rows, merge identical fields, repoint `BookingFieldValues.FieldId`, drop columns); verify with `DatabaseMigrationTests` (identical fields merged, different fields kept, required and positions kept, answers repointed, duplicates on one owner)

## 2. Domain rules and services

- [x] 2.1 `BookingFieldRules`: per-field validation, assignment validation (max 20, duplicates, required checklist) and `For` returning resolved fields (group then resource, field once, required if either); verify with `BookingFieldRulesTests`
- [x] 2.2 `BookingFieldService` (list with usage, get, save, copy, delete rejected while assigned naming owners) with event log entries and resx templates; verify with `BookingFieldServiceTests`
- [x] 2.3 `ResourceService`/`ResourceGroupService` save assignments and new fields in one transaction, `Resource.CopyAsNew` copies assignments; adapt `BookingService`, completion, emails, anonymizer to resolved fields; verify with `BookingFieldServiceTests`, `BookingServiceFieldTests`, `CopyAsNewTests`, `BookingCompletionPageTests`
- [x] 2.4 Statistics: one dimension per field in scope, label disambiguated by owners on collisions; verify with `UsageStatisticsServiceTests`
- [x] 2.5 Backups: format version 10, sections with `BookingFieldAssignments`, upgrade step 9 → 10 (split, no merge); verify with `BackupFormatTests`

## 3. UI

- [x] 3.1 Pages `/booking-fields` (list with usage, copy, delete confirmation) and `/booking-fields/new|{id}` (field form with "used by"), nav entry "Booking fields", en/de strings; verify with bUnit `BookingFieldListPagesTests`, `NavMenuTests`
- [x] 3.2 Resource and group forms: assignment list (choose field, required, reorder, remove) and "New booking field" saved with the form; verify with bUnit `BookingFieldEditorTests`, `BookingFieldPagesTests`
- [x] 3.3 Bind acceptance steps for the new and changed scenarios, list them in `covered-scenarios.txt`; run only those scenarios locally

## 4. Documentation

- [x] 4.1 Update `docs/features/booking-fields.md`, `resources.md`, `resource-groups.md`, `statistics.md`, decision log entry (shared fields with assignments, migration merge), backup format doc; verify `zensical build --strict`
- [x] 4.2 Screenshots of the field list, field form and assignment list in `pr-screenshots`

## Workflow follow-up

- Draft PR with screenshots, AI review, Joscha tries it.
- After confirmation: archive (`/openspec-archive-change`), update the Purpose of `openspec/specs/booking-fields/spec.md` (fields defined centrally and assigned), switch spec links in docs, mark ready.
