## Why

Slotter has no way to back up or restore its data from the application (#144). Operators run `pg_dump`, which is all-or-nothing, tied to the schema version and cannot restore parts or merge into a running instance. There is no download, no retention and no way to recover a single deleted resource with its bookings.

## What Changes

- New page `/backups` (heading "System"): list of stored backups, one-time backup with selected sections, download (optionally encrypted with a password), delete, restore.
- A backup is one file in a documented, versioned format: an archive with a manifest and one file of JSON records per section. It stays readable after schema changes and can be restored in parts.
- Sections: resources, roles, users, bookings, blocked times, events, announcements, event log. Selecting a section includes the sections it depends on. The event log is not selected by default; password hashes and external sign-in links can be left out. Configuration (connection strings, SMTP, LDAP, OIDC) is never part of a backup.
- Scheduled backups set on `/backups`: off, every N hours, daily or weekly at a time, with sections and retention (keep the newest N, optionally delete after N days; the newest successful backup always stays). Directory and upload limit stay in the configuration (`Backups:*`). With several app instances only one runs a scheduled backup. Failures are recorded in the event log.
- Restore from a stored or uploaded backup: a preview per section (new, identical, conflicting, only in the system), then per section "prefer backup" or "prefer system" and "keep" or "delete" records only in the system. A restore is all-or-nothing, takes a backup of the current state first, blocks changes while it runs and refuses results without an administrator or without the restoring user's account.
- Records are matched by their ID within the same instance and by name or email across instances.
- Backups from a newer format are refused; older formats are upgraded on import.
- A command line restore (`restore <file>`) for disaster recovery without a working UI. Seed data (#145) will reuse this format and import path; seeding itself is not part of this change.
- New permissions "Manage backups" (list, create, download, delete) and "Restore backups".

Decisions on the open points of #144:

- Format: own archive (ZIP, Deflate) with JSON manifest and NDJSON sections; encryption in an own documented envelope (AES-256-GCM, key from the password with PBKDF2-SHA256). No zstd and no `age`: both need extra libraries and tools, ZIP and PBKDF2 are built into .NET and readable everywhere.
- Scheduled backups and retention are set in the UI and stored in the database; frequencies instead of cron expressions.
- Conflicts are decided per section, not per record. The preview lists conflicting records with their changed fields.
- No built-in off-site targets (S3, WebDAV); operators mount a directory. Documented.

Out of scope (follow-up issues): anonymized export, encryption of stored backups with a configured key, email on failed backups, grandfather-father-son retention, decisions per record, seed data (#145).

## Capabilities

### New Capabilities

- `backups`: backup content and format, sections and dependencies, scheduled backups, storage and retention, encryption, restore with matching, preview, conflict strategies and safeguards, permissions and events.
- `backup-management-ui`: page `/backups` with list, create, download, delete, schedule settings, restore dialog with preview, navigation entry, localization.

### Modified Capabilities

None. Each capability defines its own permissions and events (access-control "Permission catalog", event-log).

## Impact

- New area `Slotter/Backups`: section registry (each data type registers its export and import; a test fails for any entity type that no section covers or explicitly excludes), writer and reader of the format, encryption, restore with matching and conflict handling, schedule stored in the database with a hosted service for the schedule and retention, command line entry in `Program.cs`.
- New configuration section `Backups` (directory, upload limit), new permissions, event types and resx texts (en, de), instance ID stored in the database (migration).
- Docs: feature page `docs/features/backups.md`, operator page on backups and restore (configuration table, file format, encryption format, `pg_dump` as additional safety net, retention and personal data), decision log entry, README and feature lists.
- New acceptance scenarios (service-level for `backups`, browser for `backup-management-ui`).
