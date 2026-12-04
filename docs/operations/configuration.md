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
| `AttributeMapping:FirstName`, `LastName`, `Email` | `givenName`, `sn`, `mail` | Directory attributes copied to the profile on each sign-in. |
| `AttributeMapping:Attributes:<key>` | | Directory attribute for the user attribute `<key>` (see [User attributes](#user-attributes)), e.g. `Attributes:employee-id` = `employeeNumber`. Mapped values are read-only for LDAP accounts and overwritten on each sign-in. The key must be defined. |

Behavior and limits: [decision 010](../development/decisions.md#010-optional-ldap-sign-in).

## User attributes

Optional additional profile fields, e.g. a student number. Section `Users:Attributes`, a list. Each entry:

| Key | Default | Meaning |
|---|---|---|
| `Key` | | Identifier, lowercase letters, digits and `-`, starting with a letter, at most 64 characters. Unique. |
| `Label` | | Field label. |
| `Labels:<culture>` | | Label for one UI language, e.g. `Labels:de`. Falls back to `Label`. |
| `Required` | `false` | A value must be entered at registration, when a user manager creates or saves an account, and when the user saves the profile (if editable there). Values delivered by LDAP are not checked. Existing accounts without a value can only be saved in the user form after a value is entered. |
| `EditableByUser` | `false` | Users enter the value at registration and change it on their profile page. Otherwise only user managers change it. |
| `MaxLength` | `256` | Maximum length of the value (1–1024). |

Example as environment variables: `Users__Attributes__0__Key=student-number`, `Users__Attributes__0__Label=Student number`, `Users__Attributes__0__Labels__de=Matrikelnummer`.

Removing an entry hides its stored values; adding it again shows them. Behavior: [user attributes spec](https://github.com/josxha/slotter/blob/main/openspec/specs/user-attributes/spec.md), [decision 020](../development/decisions.md#020-configurable-user-attributes).

## Event log

| Key | Default | Meaning |
|---|---|---|
| `EventLog:RetentionDays` | `90` | Events older than this are deleted at startup and daily (1–3650). |

## Technical log

Section `Serilog`. Log levels are set only in `Serilog:MinimumLevel`. The file sink keeps 30 daily files and rolls over at 100 MB.
