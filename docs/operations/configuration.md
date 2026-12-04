# Configuration

Slotter reads `appsettings.json` and environment variables (`Section__Key`). The defaults are in [`Slotter/appsettings.json`](https://github.com/josxha/slotter/blob/main/Slotter/appsettings.json). Invalid values stop the start with an error naming the setting.

## Instance

| Key | Default | Meaning |
|---|---|---|
| `App:PublicUrl` | | Public URL of the instance, e.g. `https://slotter.example.org/`. Used for links in emails. Required when email is enabled. |
| `App:Currency` | `EUR` | ISO 4217 code of the one currency for all prices, e.g. `CHF`. Shown with its symbol and the number format of the UI language. Changing it does not convert stored prices. An unknown code stops the start. |
| `OpeningHours:TimeZone` | `Europe/Berlin` | Time zone of opening hours and of times shown in the event log. |
| `ConnectionStrings:DefaultConnection` | `DataSource=Data/app.db;Cache=Shared` | SQLite database. |

## Email

See [Email](email.md).

## LDAP

Optional sign-in against an LDAP directory. Off unless `Ldap:Enabled` is true and `Ldap:Host` is set.

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | `false` | Use LDAP sign-in. |
| `Host`, `Port` | , `636` | Directory server. |
| `UseSsl`, `StartTls` | `true`, `false` | Transport security. |
| `BindDn`, `BindPassword` | | Account for the user search. |
| `BaseDn`, `Filter` | | Search base and additional filter, e.g. `ou=users,dc=example,dc=org` and `(objectclass=posixaccount)`. |
| `UserIdAttribute` | `uid` | Attribute matched against the entered user name. |
| `RequiredGroup` | | Only members of this group may sign in. |
| `FallbackToLocalWhenUserNotFound` | `true` | Try local sign-in if the user is not in the directory or the directory is unreachable. |
| `TimeoutSeconds` | `10` | Directory timeout. |
| `AttributeMapping:*` | see `appsettings.json` | Directory attributes copied to the profile on each sign-in. |

Behavior and limits: [decision 010](../development/decisions.md#010-optional-ldap-sign-in).

## Event log

| Key | Default | Meaning |
|---|---|---|
| `EventLog:RetentionDays` | `90` | Events older than this are deleted at startup and daily (1–3650). |

## Technical log

Section `Serilog`. Log levels are set only in `Serilog:MinimumLevel`. The file sink keeps 30 daily files and rolls over at 100 MB.
