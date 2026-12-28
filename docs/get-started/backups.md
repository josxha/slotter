# Backups and restore

Backups in the browser are described in [Backups](../features/backups.md). This page covers storage, the command line, the file format and the database dump that remains the safety net for updates.

## Storage

Backups are written to `Backups:Directory` (default `Data/backups`, inside the `/app/Data` volume of the Docker image). Several instances on one database share the schedule; each scheduled time runs once. Give them a shared directory if every instance should list the same files. Backups hold personal data; protect the directory and downloaded files like the database. Stored backups are not encrypted; downloads can be.

| Key | Default | Meaning |
|---|---|---|
| `Backups:Directory` | `Data/backups` | Directory of stored backups, relative to the application directory or absolute. |
| `Backups:MaxUploadMegabytes` | `1024` | Largest file accepted by **Upload and restore**. |

Schedule and retention are set on the backups page, not in the configuration.

## Command line

The image runs a command instead of the web server when the first argument is `backup` or `restore`. It uses the same configuration and database; migrations run first.

```sh
docker run --rm -v slotter-data:/app/Data -e ConnectionStrings__DefaultConnection="..." \
  ghcr.io/josxha/slotter:dev backup --output /app/Data/full.zip

docker run --rm -v slotter-data:/app/Data -e ConnectionStrings__DefaultConnection="..." \
  ghcr.io/josxha/slotter:dev restore /app/Data/full.zip
```

| Command | Options |
|---|---|
| `backup` | `--sections roles,users,...` (default: all but `eventlog`), `--without-secrets`, `--output <file>` (copy of the stored backup) |
| `restore <file>` | `--sections ...` (default: all sections of the file), `--password-file <file>` for encrypted files, `--prefer-backup` (differing records take the backup's values), `--delete` (records only in the system are deleted) |

Section names: `roles`, `users`, `resources`, `budgets`, `blockedtimes`, `events`, `bookings`, `announcements`, `emailtemplates`, `wiki`, `projects`, `quizzes`, `eventlog`. Exit code 0 means success, 1 a failed backup or restore, 2 invalid arguments. Disaster recovery: start the new instance once so the database is created, then run `restore` with the last full backup. The backup must contain the `users` section with at least one active administrator; otherwise the restore is rejected. The new database is another instance, so restored bookings, events and other records get new IDs, and links to them in earlier emails no longer work.

## File format

A backup is a ZIP file:

- `manifest.json`: format version, Slotter version, instance id, creation time (UTC), kind, whether passwords were left out, and per section the number of rows and the SHA-256 of its file.
- `sections/<section>.ndjson`: one JSON object per line, `{"table": "<table>", "row": {<column>: <value>}}`, in an order where referenced rows come first.

Rows hold the columns of the database tables. Slotter reads files of its own and older format versions; a newer format version is rejected. Backups of format 9 and older hold one booking field per resource or group. Restored after the update that merges identical booking fields, they bring the merged fields back as separate fields: unassigned if the system values are kept, assigned to their groups and resources again if the backup is preferred. Encrypted downloads (`.zip.enc`) wrap the ZIP file: header `SLOTTERENC`, version, PBKDF2-SHA256 key derivation from the UTF-8 password in Unicode form NFC (600,000 iterations, random salt) and AES-256-GCM in 64 KiB chunks. Details: [decision 049](../development/decisions.md#049-logical-backups-as-versioned-ndjson-sections).

## Database dump

Backups are logical and restore data, not the database schema. Before an update, also take a `pg_dump` (see [Update](index.md#update)): only a dump brings back an older schema when you return to an older image.
