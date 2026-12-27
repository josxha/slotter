# Tasks

## 1. Model and migration

- [ ] 1.1 Add `AccessSource`, `HoursSource`, nullable `DefaultScheduleId` to `Resource`; `AccessMode`, `ResourceGroupRole`, `DefaultScheduleId`, `ResourceGroupRoleSchedule` to `ResourceGroup`; configure in `ApplicationDbContext`; verify with the migration test that the model has no pending changes
- [ ] 1.2 Add EF Core migration that keeps existing resources on `Own` and groups on `None`; verify with a migration test on seeded data
- [ ] 1.3 Extend `Resource.CopyAsNew` with the sources; verify in `ResourceTests`

## 2. Domain rules

- [ ] 2.1 Add `EffectiveResourceSettings` resolver; verify with unit tests for each source and group setting, including `GroupAndOwn` with group access `All`
- [ ] 2.2 Use the resolver in `BookingRules` (access, applicable schedules) and `BookingCalendarService`; verify in `BookingRulesTests` and `BookingCalendarServiceTests`
- [ ] 2.3 Validate sources in `ResourceRules` (group lacks setting, own default schedule required for `Own`, own role required for `GroupAndOwn`); verify in `ResourceRulesTests`

## 3. Services

- [ ] 3.1 `ResourceService`: load group settings, clear own values for `Group` sources on save; verify in `ResourceServiceTests`
- [ ] 3.2 `ResourceGroupService`: save access and opening hours, reject removing settings in use and duplicate role schedules; verify in `ResourceGroupServiceTests`
- [ ] 3.3 Schedule deletion (`OpeningHoursService`) and role deletion check group usage; verify in their service tests
- [ ] 3.4 Backup format: new fields, version bump, upgrade step; verify in `BackupFormatTests`

## 4. UI

- [ ] 4.1 Group form: booking access and opening hours with role schedules, resx en/de; verify with bUnit tests
- [ ] 4.2 Resource form: source choices when the group has the setting, group values read-only, "from group" preselected for new resources, resx en/de; verify with bUnit tests
- [ ] 4.3 Resource list: effective default schedule and access, marked when from the group; verify with bUnit tests

## 5. Acceptance tests and docs

- [ ] 5.1 Bind the new and changed scenarios and list them in `covered-scenarios.txt`; run only those locally
- [ ] 5.2 Update `docs/features/resources.md` and `docs/features/resource-groups.md` (spec links to the change); verify `zensical build --strict`
- [ ] 5.3 Screenshots of group form, resource form and resource list to `pr-screenshots`

## Workflow follow-up

- AI review and fixes, the person tries the PR and confirms, then archive (`/openspec-archive-change`) with spec links moved to `openspec/specs/`, then ready.
