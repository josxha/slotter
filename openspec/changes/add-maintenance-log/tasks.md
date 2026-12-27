## 1. Instance names

- [ ] 1.1 `ResourceInstance` entity, unique index per resource, migration with names "1".."n" for existing resources (verify: migration test in `Slotter.Tests`)
- [ ] 1.2 `ResourceService` validates and saves names, keeps `Instances` equal to the row count, no rows for one instance (verify: `ResourceServiceTests` for duplicate, same name in two resources, back to one instance, copy)
- [ ] 1.3 Resource form: name per instance, next free number, remove per row (verify: bUnit `ResourceFormTests`)
- [ ] 1.4 Delete dialog names maintenance entries (verify: bUnit test)

## 2. Maintenance log

- [ ] 2.1 Permission `MaintainResources` in `Permissions.All` and category "Resources", resx name and description (verify: `PermissionsTests`)
- [ ] 2.2 `MaintenanceEntry`, `MaintenanceRules` (validation, order, last entry per resource and instance) (verify: `MaintenanceRulesTests`)
- [ ] 2.3 `MaintenanceService` with permission check, instance name kept on removal and updated on rename, event log entries (verify: `MaintenanceServiceTests`)
- [ ] 2.4 `IUserDeletionParticipant` sets author to "deleted user" (verify: service test)
- [ ] 2.5 Resource deletion deletes entries (verify: `ResourceServiceTests`)

## 3. Pages

- [ ] 3.1 `/maintenance` overview with search and instance rows (verify: bUnit test)
- [ ] 3.2 `/maintenance/{resourceId}` log with instance filter, entry dialog, delete confirmation (verify: bUnit tests)
- [ ] 3.3 Nav entry after "Blocks"; en and de resx for all texts and entry types (verify: bUnit nav test, resx completeness test)

## 4. Backups

- [ ] 4.1 New sections, format version +1 with upgrade generating instance names (verify: `BackupFormatTests`, round-trip test)

## 5. Acceptance tests

- [ ] 5.1 Bind the new scenarios and list them in `covered-scenarios.txt`; update bindings for the changed delete dialog scenario (verify: local run of the changed scenarios)

## 6. Docs

- [ ] 6.1 Feature page `docs/features/maintenance.md`, resource feature page (instance names), README feature list, `docs/index.md` card, `docs/features/index.md` table (verify: Zensical strict build)
- [ ] 6.2 Privacy data inventory: maintenance entries with author (verify: review)
- [ ] 6.3 Decision log entry (verify: review)
