## Context

Slotter stores all data in PostgreSQL through EF Core (`ApplicationDbContext`). Writing transactions are serialized by `WriteLock`. Background work runs as hosted services (`EventLogRetentionService`). There is no table for settings and no stored files besides the database. IDs are `int` identities; accounts use string IDs from Identity. Seed data (#145) will import files of the same format through the same code.

## Goals / Non-Goals

**Goals:**
- Logical, versioned backup format that survives schema changes and can be restored in parts and into another instance.
- One import path for UI restore, command line restore and later seeding.
- New data types cannot be left out of backups by accident.

**Non-Goals:**
- Replacing `pg_dump` for full disaster recovery; it stays the documented additional safety net.
- Anonymized export, encryption of stored backups, failure emails, grandfather-father-son retention, decisions per record, off-site targets (follow-up issues if needed).

## Decisions

- **Section registry**: each section is an `IBackupSection` (name, dependencies, export, preview, import) registered in DI by its feature area. A unit test walks the EF model and fails for any entity type that no section claims and that is not on an explicit exclusion list (Identity tokens, migration lock, `BackupOrigins`, `BackupRuns`, `BackupSchedule`, `InstanceSettings`). Alternative: one exporter over all tables → no control over references and natural keys.
- **Records**: sections write dedicated record types (not EF entities) as NDJSON, one record per line. A record carries its source ID and, for each reference, the source ID plus the natural key of the target (e.g. a booking has `userId`, `userEmail`, `resourceId`, `resourceName`). Child data (resource options, opening hours, booking fields, registrations) is nested in its parent record, so a parent is compared and replaced as a whole. This also lets #145 write records without IDs.
- **Archive**: ZIP with Deflate (`System.IO.Compression`), `manifest.json` and `sections/<name>.ndjson`. Checksum SHA-256 per section file. File name `slotter-<yyyyMMdd-HHmmss>-<kind>.zip`. Written to `<name>.zip.tmp` and renamed on success, so failures leave no file. The list reads the manifests and caches them by file name and modification time. Alternatives: tar + zstd (needs a library, worse tooling on Windows), JSON per table in one document (not streamable).
- **Format version**: one integer in the manifest, starting at 1. Upgrade steps `IBackupUpgrade` (N → N+1) rewrite the records of a section as `JsonObject` before import. A test compares a JSON schema generated from the record types with the committed `Slotter/Backups/format-v<N>.json` and fails when the records change without a new version and an upgrade step.
- **Consistent export**: export runs in one read-only `REPEATABLE READ` transaction (one PostgreSQL snapshot) with `SkipWriteLock`, so it does not block writes. Records are streamed (`AsAsyncEnumerable`), not held in memory.
- **Instance and origins**: table `InstanceSettings` (one row, `InstanceId` GUID created by the migration, restore flag). Table `BackupOrigins` (source instance, section, source ID → local ID, unique) is filled by every restore into another instance. Matching order: same instance → ID; origin entry → local ID; natural key; otherwise new. Makes repeated restores and seeding idempotent.
- **Preview and diff**: the backup's records are compared with the current records mapped to the same record type; field-wise comparison gives identical, conflicting (with changed fields) or new; current records without a match are "only in the system". Each section is loaded into memory for the preview and the restore; tens of thousands of bookings fit in a few MB. Large sections are a risk, see below.
- **Restore**: order follows the dependencies (roles, users, resources, blocked times, events, bookings, announcements, event log). One transaction (with `WriteLock`), so all sections commit together. Deleting records "only in the system" uses the existing deletion rules of each feature (account deletion participants, resource deletion with its bookings); these services get overloads that take the open context. The lockout check runs inside the transaction before commit. Users restored with secrets get the stored password hash and security stamp; accounts restored without get none.
- **Maintenance mode**: the restore sets `InstanceSettings.RestoreRunningSince` and a heartbeat in its own committed transaction, then takes the safety backup and runs the restore transaction, then clears the flag. Each instance polls the flag every 2 seconds into a singleton; the `WriteLock` interceptor rejects writing transactions with `MaintenanceException` while it is set (the restore's own context is exempt). The layout shows the notice. A heartbeat older than 2 minutes counts as no restore (crashed process).
- **Schedule**: stored in the database (table `BackupSchedule`, one row: frequency, interval hours, time, weekday, sections, without secrets, keep last, max age days), edited on `/backups`. A pure `BackupScheduleRules.NextOccurrence(settings, now, timeZone)` computes the next time in `OpeningHours:TimeZone` (unit-tested, incl. daylight saving changes; a skipped local time runs at the next valid time, a repeated one once). A hosted service re-reads the row every minute, so changes in any instance apply without restart, waits for the next occurrence and inserts a row into `BackupRuns` (unique `ScheduledFor`); only the instance whose insert succeeds runs the backup. Alternatives: cron expression in configuration (no UI, operators must know cron syntax), Quartz.NET (much larger for one job). Directory and upload limit stay in configuration: they concern the server and must not be changed from the browser.
- **Encryption envelope** (`.zip.enc`): header `SLOTTERENC`, version 1, KDF id (1 = PBKDF2-HMAC-SHA256), iterations (600 000), 16-byte salt, chunk size (64 KiB), 8-byte random nonce prefix; then chunks encrypted with AES-256-GCM, nonce = prefix + 4-byte chunk counter, associated data = header + final-chunk flag, 16-byte tag per chunk. Streams in both directions; truncation and reordering are detected. Documented on the operator page. Alternatives: `age` (no maintained .NET library, users need the age tool to open the file), ZIP AES (PBKDF2-SHA1 with 1000 iterations, weak), Argon2id (needs a native library).
- **Download and upload**: download through an endpoint `GET /backups/files/{name}` (plain) and `POST /backups/files/{name}` (form with password, antiforgery), both behind the policy "Manage backups"; the password never appears in a URL. Upload through `InputFile` streamed into the backup directory as kind "uploaded", limited by `Backups:MaxUploadMegabytes`.
- **Command line**: `Program.cs` checks `args[0]` for `backup` or `restore`, builds the same service provider without starting the web server, runs migrations and the command, prints a summary and returns an exit code. Manual option parsing; the commands are small.
- **Permissions and events**: `ManageBackups` and `RestoreBackups` in category "System"; event types `Backups.Created`, `Backups.Failed`, `Backups.Downloaded`, `Backups.Deleted`, `Backups.Restored`, `Backups.RestoreFailed`, `Backups.ScheduleChanged`.
- **Decision log**: entry 048 summarizes format, envelope and matching.

## Risks / Trade-offs

- [Restore of very large sections needs memory and holds the write lock for its duration] → sections are loaded one at a time; the maintenance notice tells users; `pg_dump` stays the recommendation for very large instances.
- [Delete-mode restore must follow every feature's deletion rules] → reuse the feature services with the open context; integration test per section.
- [Format drift when a migration changes data without a new format version] → schema snapshot test fails the build.
- [Backups keep personal data that data cleanup removed] → documented; preview warns; `MaxAgeDays` limits the age.
- [Password-protected files are only as strong as the password] → minimum 12 characters, 600 000 PBKDF2 iterations.

## Migration Plan

- Migration adds `InstanceSettings` (with one row), `BackupSchedule` (one row, off), `BackupOrigins`, `BackupRuns`. No existing data changes.
- Scheduled backups are off until an administrator sets a schedule; the Docker image's `/app/Data` volume holds the default directory. Operator docs recommend another storage for the directory.
