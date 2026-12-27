# Self-hosting

Slotter runs as one Docker container with a PostgreSQL database. This section is for operators: trying Slotter, installing and updating it, [configuration](configuration.md), [email](email.md) and [backups](backups.md).

## Try it locally

Requires [Docker](https://docs.docker.com/get-started/get-docker/) (Docker Desktop on Windows and macOS) and [Git](https://git-scm.com/downloads).

```sh
git clone https://github.com/josxha/slotter.git
cd slotter
docker compose up
```

This starts Slotter at http://localhost:8080 with PostgreSQL and [Mailpit](https://mailpit.axllent.org/), which catches all sent email at http://localhost:8025. Register the [first account](../features/sign-in.md#first-administrator), then set up [opening hours](../features/opening-hours.md), [resources](../features/resources.md) and [roles](../features/roles.md). Stop it with ++ctrl+c++; `docker compose down -v` also deletes the data.

## Install with Docker

Images are published to `ghcr.io/josxha/slotter`: tag `dev` for the latest `main`, version tags (e.g. `1.2.3`) and `latest` for releases.

Slotter needs a PostgreSQL database (tested with version 17). Create an empty database with a UTF-8 locale and a user that owns it; Slotter creates the tables at startup. Under the `C` locale, search ignores case only for ASCII letters (not for umlauts):

```sql
CREATE USER slotter PASSWORD '...';
CREATE DATABASE slotter OWNER slotter ENCODING 'UTF8' LC_COLLATE 'en_US.UTF-8' LC_CTYPE 'en_US.UTF-8' TEMPLATE template0;
```

```sh
docker run -d -p 8080:8080 -v slotter-data:/app/Data \
  -e ConnectionStrings__DefaultConnection="Host=db.example.org;Database=slotter;Username=slotter;Password=..." \
  -e App__PublicUrl=https://slotter.example.org/ \
  ghcr.io/josxha/slotter:dev
```

- `compose.yaml` shows a setup with PostgreSQL in a container next to Slotter.
- `/app/Data` holds the technical log (`logs/`) and stored backups (`backups/`). Mount a volume there to keep them.
- Settings are passed as environment variables, `:` becomes `__` (e.g. `Email__Host`). See [Configuration](configuration.md).
- Behind a reverse proxy that terminates TLS, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` and let the proxy send `X-Forwarded-For` and `X-Forwarded-Proto`. Slotter then sees the public scheme (`https`), e.g. for sign-in redirects.
- After the first start, create the first account. It becomes administrator (see [Accounts and sign-in](../features/sign-in.md#first-administrator)).

## Update

1. Back up the database (e.g. `pg_dump`; a Slotter [backup](backups.md) does not restore an older schema). Database migrations run automatically at startup and cannot be undone; restoring the backup is the only way back to an older image.
2. Pull the new image and restart the container.

If the start fails before migrating, the log names the reason and nothing was changed. Start the previous image, fix the data and update again. Such checks:

- Accounts with the same email (case-insensitive): the log lists each email with its user names. An email belongs to at most one account, so change or remove it on all but one account (Users and roles → Users). LDAP and OIDC accounts get their email from the directory or provider, and the previous version writes it back on every sign-in. For them, stop Slotter and remove the email in the database, then start the new image, which keeps the email empty while another account uses it:

    ```sql
    UPDATE "AspNetUsers" SET "Email" = NULL, "NormalizedEmail" = NULL WHERE "UserName" = 'jdoe';
    ```

Some updates convert existing data after migrating:

- Booking settings per group: resources without a group move into a new group "Other" (named in the content language). Each group takes the most common settings of its resources as its defaults; a resource that differs keeps its value as an override. Check the groups under Resources → Resource groups after the update.

## Logs

- Business events (sign-ins, changes, delivery failures, errors) are in the [event log](../features/event-log.md).
- The technical log is written as JSON lines to the console and to `Data/logs/slotter-<date>.json`.

## Next steps

- [Configuration](configuration.md): instance URL, time zone, currency, sign-in methods, user and booking fields.
- [Email](email.md): SMTP settings for confirmation, invitation and booking emails.
