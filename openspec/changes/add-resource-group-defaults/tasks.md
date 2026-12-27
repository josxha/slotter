# Tasks

## 1. Model and migration

- [x] 1.1 Add owned type `BookingSettings`, `ResourceOverrides` flags, group access roles and role schedules; require the group in validation; remove `ResourceRole.Kind`; verify with the model snapshot test that no changes are pending
- [x] 1.2 Migration plus `ResourceSettingsUpgrade` (group "Other", most-used defaults, override flags, empty groups); verify in `ResourceSettingsUpgradeTests` covering existing names, groups without resources and missing schedules
- [x] 1.3 `Resource.CopyAsNew` copies overrides; verify in `CopyAsNewTests`

## 2. Domain rules

- [x] 2.1 Resolver as `Resource` properties; verify in `ResourceGroupDefaultsTests` and `CopyAsNewTests`, overridden and not
- [x] 2.2 Shared `BookingSettings` validation used by groups and resources; verify in `ResourceRulesTests` and new group rule tests
- [x] 2.3 `BookingRules`, `BookingCalendarService`, events and usage statistics use the resolver; verify in their existing tests plus cases with group values

## 3. Services

- [x] 3.1 `ResourceService`: group required, clear non-overridden values, load group graph; verify in `ResourceServiceTests`
- [x] 3.2 `ResourceGroupService`: save defaults, roles, role schedules, re-check its resources; verify in `ResourceGroupDefaultsTests`
- [x] 3.3 Schedule and role deletion check groups; verify in `ResourceGroupDefaultsTests`
- [x] 3.4 Backup format +1 with upgrade step using the migration rules; verify in `BackupFormatTests`

## 4. UI

- [x] 4.1 Shared settings components; group form with all defaults; resx en/de; verify with bUnit tests
- [x] 4.2 Resource form: group required, "Overrides …" switches showing group values while off; resx en/de; verify with bUnit tests
- [x] 4.3 Resource list marks overrides, no "without group"; calendar and statistics without "No group"; verify with bUnit tests

## 5. Acceptance tests and docs

- [x] 5.1 Update bindings of changed scenarios, bind new ones, list them in `covered-scenarios.txt`; run only those locally
- [x] 5.2 Update `docs/features/resources.md`, `docs/features/resource-groups.md` and the update notes in `docs/get-started/` (breaking: group required); spec links to the change; verify `zensical build --strict`
- [x] 5.3 Decision log entry for group defaults with resource overrides
- [x] 5.4 Screenshots of group form, resource form and resource list to `pr-screenshots`

## Workflow follow-up

- AI review and fixes, the person tries the PR and confirms, then archive (`/openspec-archive-change`) with spec links moved to `openspec/specs/`, then ready.
