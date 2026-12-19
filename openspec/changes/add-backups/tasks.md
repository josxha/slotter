## 1. Format and sections

- [x] 1.1 `BackupOptions` (`Backups:Directory`, `Backups:MaxUploadMegabytes`) with startup validation; verified by unit tests
- [x] 1.2 Migration for `InstanceSettings`, `BackupSchedule`, `BackupOrigins`, `BackupRuns`; verified by migration build and database tests
- [x] 1.3 `BackupCatalog` and `BackupModel` from the EF model, dependency resolution, archive writer/reader with manifest and checksums, format version and upgrade pipeline; verified by unit tests (round trip, damaged file, newer and older version) and the model coverage test
- [x] 1.4 Generic table export (`row_to_json`), matching and import (`json_populate_record`) for all sections; verified by integration tests per section (round trip into an empty database, same instance, other instance, repeated restore)
- [x] 1.5 Column snapshot `backup-format-v1.json` and test

## 2. Backups and retention

- [x] 2.1 `BackupService`: create (snapshot export, temp file and rename), list, delete, permissions, events; verified by service-level bindings for "Backup permissions", "Backup sections", "Section dependencies", "Backup storage", "Delete a backup", "Failed backups recorded", "Consistent content"
- [x] 2.2 Schedule settings with validation and event; `BackupScheduleRules.NextOccurrence` with unit tests (intervals, weekly, daylight saving); scheduled backup service with `BackupRuns` and retention; verified by tests with a fake clock for "Scheduled backups", "One scheduled run across instances", "Retention"
- [x] 2.3 Encryption envelope and download endpoints; verified by unit tests (round trip, wrong password, truncation) and bindings for "Encrypted download"

## 3. Restore

- [x] 3.1 Preview with diff per section; verified by bindings for "Restore preview"
- [x] 3.2 Restore transaction with strategies, delete mode through the database's delete rules, lockout check, safety backup, events; verified by bindings for "Record matching", "Conflict strategy", "Records only in the system", "All-or-nothing restore", "Backup before restore", "No lockout by a restore", "Event log optional", "Secrets in backups"
- [x] 3.3 Restore advisory lock and rejection of writes; verified by bindings for "No changes during a restore"
- [x] 3.4 Command line `backup` and `restore`; verified by an integration test that runs both against a test database

## 4. UI

- [x] 4.1 Page `/backups` with list, create, download, delete dialogs, schedule form, navigation entry, permissions in resx (en, de); verified by browser bindings for "Backups page", "Create a backup", "Schedule settings", "Download a backup", "Delete a backup from the list", "Backups navigation entry", "Localized backups page"
- [x] 4.2 Restore and upload dialog with preview, conflict details and confirmation; verified by browser bindings for "Restore dialog", "Confirm a restore"
- [x] 4.3 Maintenance notice in the layout; verified by binding for "Maintenance notice"
- [x] 4.4 bUnit tests for the dialogs' validation branches

## 5. Docs

- [x] 5.1 `docs/features/backups.md`, feature lists in README, `docs/index.md`, `docs/features/index.md`
- [x] 5.2 Operator page on backups: configuration table (directory, upload limit), file and encryption format, command line, `pg_dump` as safety net, personal data and retention, no configuration in backups
- [x] 5.3 Decision 048 in `docs/development/decisions.md`; arc42 building block view
- [ ] 5.4 Screenshots for the pull request on `pr-screenshots`

## Workflow follow-up

- Human review, then `openspec archive add-backups` and spec links in `docs/` to `openspec/specs/`.
