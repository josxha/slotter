# Tasks

## 1. Overrides

- [ ] 1.1 Add override flags to `ValueRow`, initialise from the value and apply defaults on save; verify with bUnit tests in `ResourceOptionPagesTests` (new value shows no override inputs, turning off slot length saves null, existing restricted value opens with roles on, entered value kept when toggled off and on).
- [ ] 1.2 Add switches "Overrides price", "Overrides slot length", "Overrides minimum duration", "Overrides end rule", "Only for selected roles" with en/de strings; verify `dotnet test Slotter.Tests --filter "FullyQualifiedName~ResourceOptionPagesTests"` and the resx tests pass.

## 2. One open value and summary

- [ ] 2.1 Add `ResourceText.ValueSummary` and unit tests for price modes, units, booking rules, roles and "As the resource".
- [ ] 2.2 Render values as expansion panels with one open value; open new values and the first value with an error after a rejected save; mark rows with errors; verify with bUnit tests.

## 3. Duplicate

- [ ] 3.1 Add "duplicate" per value (copy of row, flags and roles, name with "(copy)", directly after the source); verify with a bUnit test that saves the copy and leaves the source unchanged.

## 4. Order of values

- [ ] 4.1 Add `ResourceOptionValue.Position`, migration (default 0; ties ordered by id), save positions from the form order and read by `(Position, Id)` in `ResourceOptionService`, `ResourceService` and `CopyAsNew`; verify with `ResourceOptionServiceTests` (saved order, booking order, copy keeps order) and the full `dotnet test Slotter.Tests` (migration).
- [ ] 4.2 Raise the backup format to 5 with an upgrade step for `ResourceOptionValues.Position`; verify with the backup format tests (snapshot, upgrade of a version-4 row) and update `docs/get-started/backups.md` if it names the version.
- [ ] 4.3 Add move up/down and drag to the option form, duplicate inserts after the source; verify with bUnit tests.

## 5. Acceptance tests and docs

- [ ] 5.1 Bind the new resource-management-ui scenarios and list them in `covered-scenarios.txt`; update existing option-form bindings that fill hidden fields; run only those scenarios locally.
- [ ] 5.2 Update `docs/features/resource-options.md` and replace `docs/images/screenshots/option-values.png`; verify the docs build in strict mode.
- [ ] 5.3 Take screenshots for the pull request (`pr-screenshots`).

## Workflow follow-up

- AI review and fixes, the person tries the pull request, then archive (`/openspec-archive-change`) and mark ready.
