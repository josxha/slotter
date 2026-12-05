# Operations

## Run with Docker

Images are published to `ghcr.io/josxha/slotter`: tag `dev` for the latest `main`, version tags (e.g. `v1.2.3`) for releases.

```sh
docker run -d -p 8080:8080 -v slotter-data:/app/Data \
  -e App__PublicUrl=https://slotter.example.org/ \
  ghcr.io/josxha/slotter:dev
```

- `/app/Data` holds the SQLite database (`app.db`) and the technical log (`logs/`). Mount a volume there.
- Settings are passed as environment variables, `:` becomes `__` (e.g. `Email__Host`). See [Configuration](configuration.md).
- `compose.yaml` in the repository is for test operation: it starts Slotter with Mailpit as mail server.
- After the first start, create the first account. It becomes administrator (see [Accounts and sign-in](../user-guide/sign-in.md#first-administrator)).

## Update

1. Back up `app.db`. Database migrations run automatically at startup and cannot be undone; restoring the backup is the only way back to an older image.
2. Pull the new image and restart the container.

Version notes:

- Resource groups and options: materials become values of the option "Material". The per-resource self-booking setting is removed; after the update nobody can book themselves until a role holds "Book resources".

If a start was interrupted during a migration, later starts fail with a timeout. Run `DELETE FROM "__EFMigrationsLock";` on the database, then restart. Details: [decision 015](../development/decisions.md#015-apply-migrations-at-startup).

## Logs

- Business events (sign-ins, changes, delivery failures, errors) are in the [event log](../user-guide/event-log.md).
- The technical log is written as JSON lines to the console and to `Data/logs/slotter-<date>.json`.
