# Tasks

## 1. Model and migration

- [ ] 1.1 Add owned type `BookingSettings`, `ResourceOverrides` flags, group access roles and role schedules; make `Resource.GroupId` required; remove `ResourceRole.Kind`; verify with the model snapshot test that no changes are pending
- [ ] 1.2 Migration with data steps (group "Other", most-used defaults, override flags, empty groups); verify with a migration test on seeded data covering ties, groups without resources and missing schedules
- [ ] 1.3 `Resource.CopyAsNew` copies overrides; verify in `ResourceTests`

## 2. Domain rules

- [ ] 2.1 `ResourceSettings` resolver; verify with unit tests per setting, overridden and not
- [ ] 2.2 Shared `BookingSettings` validation used by groups and resources; verify in `ResourceRulesTests` and new group rule tests
- [ ] 2.3 `BookingRules`, `BookingCalendarService`, events and usage statistics use the resolver; verify in their existing tests plus cases with group values

## 3. Services

- [ ] 3.1 `ResourceService`: group required, clear non-overridden values, load group graph; verify in `ResourceServiceTests`
- [ ] 3.2 `ResourceGroupService`: save defaults, roles, role schedules, re-check resources on slot length change; verify in `ResourceGroupServiceTests`
- [ ] 3.3 Schedule and role deletion check groups; verify in `OpeningHoursServiceTests` and role service tests
- [ ] 3.4 Backup format +1 with upgrade step using the migration rules; verify in `BackupFormatTests`

## 4. UI

- [ ] 4.1 Shared settings components; group form with all defaults; resx en/de; verify with bUnit tests
- [ ] 4.2 Resource form: group required, "Overrides …" switches showing group values while off; resx en/de; verify with bUnit tests
- [ ] 4.3 Resource list marks overrides, no "without group"; calendar and statistics without "No group"; verify with bUnit tests

## 5. Acceptance tests and docs

- [ ] 5.1 Update bindings of changed scenarios, bind new ones, list them in `covered-scenarios.txt`; run only those locally
- [ ] 5.2 Update `docs/features/resources.md`, `docs/features/resource-groups.md` and the update notes in `docs/get-started/` (breaking: group required); spec links to the change; verify `zensical build --strict`
- [ ] 5.3 Decision log entry for group defaults with resource overrides
- [ ] 5.4 Screenshots of group form, resource form and resource list to `pr-screenshots`

## Workflow follow-up

- AI review and fixes, the person tries the PR and confirms, then archive (`/openspec-archive-change`) with spec links moved to `openspec/specs/`, then ready.
