# Design

## Context

- Logging uses `ILogger` with the default console provider. `RoleService`, `LdapUserSync`, `LdapAuthenticator` and the Identity pages already log changes and sign-ins as text.
- `OpeningHoursService.SaveAsync`/`DeleteAsync` have no actor parameter. `RoleService` takes the acting `ClaimsPrincipal`.
- Accounts are created and deleted through `SlotterUserManager` (overrides `CreateAsync`, `DeleteAsync`).
- Sign-in: `Login.razor` (local and LDAP), `ExternalLogin.razor`, 2FA pages. All successful sign-ins end in `SignInManager.SignInWithClaimsAsync`.
- No email sending exists (`IdentityNoOpEmailSender`). No bookings exist.
- Local time zone comes from `OpeningHours:TimeZone`.
- Database file `Data/app.db`; `Data/` is the directory operators persist.

## Goals / Non-Goals

**Goals:**
- One recording API used by all features, including later ones (email, bookings).
- Event texts localized at display time, not at write time.
- Filter queries served by indexes.

**Non-Goals:**
- Writing all `ILogger` output to the database.
- Showing or searching the technical log in the UI.
- Recording read access (who viewed what).
- Recording exceptions inside interactive Blazor circuits as events.

## Decisions

### D1 Business events in the database, technical log as rolling file
Events needed for the UI go to table `EventLogEntries`. Everything else stays in `ILogger` output, written by Serilog as compact JSON lines (CLEF) to console and to `Data/logs/slotter-<date>.json`, daily rolling, `retainedFileCountLimit` 30, `fileSizeLimitBytes` 100 MB with `rollOnFileSizeLimit` (at most about 3 GB). Serilog settings, including log levels, live in the `Serilog` configuration section; the `Logging` section is removed so levels are set in one place.
- Alternative: everything in the database. Rejected: high volume from framework logs; database errors could not be logged.
- Alternative: only a rolling file, UI parses files. Rejected: filtering by user or affected object needs parsing every file. Retention counts files, not days per event. Files are lost on container restart without a volume.

### D2 Entity
`EventLogEntry`: `Id` (long), `OccurredAt` (UTC), `Level` (enum Information, Warning, Error, stored as string), `Category` (enum Authentication, Roles, OpeningHours, System, Email; string), `Type` (string, e.g. `MemberAdded`), `ActorUserId` (nullable, no foreign key), `ActorName`, `SubjectType` (nullable string: User, Role, OpeningHoursSchedule; Booking later), `SubjectId`, `SubjectName`, `Details` (JSON object of string values), `RequestId`.
- No foreign keys: events must survive deletion of users, roles and schedules. Names are snapshots.
- Indexes: `OccurredAt`; `(ActorUserId, OccurredAt)`; `(SubjectType, SubjectId, OccurredAt)`; `(Category, OccurredAt)`.
- Event types are constants per category in `EventTypes.cs`. `Email.DeliveryFailed` is defined but not yet emitted.

### D3 Recording API
`IEventRecorder.RecordAsync(EventRecord record, CancellationToken)` with `EventRecord(Level, Category, Type, Actor?, Subject?, Details)`. Helpers build `Actor` from a `ClaimsPrincipal` or `ApplicationUser`. `EventRecorder`:
- Writes through its own short-lived context from `IDbContextFactory`, after the caller's operation succeeded. Not part of the caller's transaction.
- Catches all exceptions except cancellation and logs them with `LogError` (requirement "Recording does not affect operations").
- Logs every event to `ILogger` at the matching level with type, actor and subject as properties (requirement "Technical log output"). Existing `logger.LogInformation` calls in `RoleService` are replaced by `RecordAsync`.
- Cuts names and detail values to 256 characters; detail values can come from anonymous input (entered user name). `Login.razor` limits the user name to 256 characters.
- Stores `RequestId` only when the caller passes it (unhandled exceptions). Events from interactive components have no matching error page.
- Alternative: EF Core `SaveChanges` interceptor that derives events from entity changes. Rejected: cannot express sign-ins or errors; role claim changes are not meaningful events without context.

### D4 Callers
- `RoleService`: after each successful change.
- `OpeningHoursService.SaveAsync`/`DeleteAsync`: new parameter `ClaimsPrincipal actor`; pages pass the user from `AuthenticationState`.
- `SlotterUserManager.CreateAsync`/`DeleteAsync`: `AccountCreated`/`AccountDeleted` with login method in details.
- `SlotterSignInManager : SignInManager<ApplicationUser>` overrides `SignInWithClaimsAsync`: records `SignInSucceeded`; method from the authentication method claim (none → local, `ldap`, else provider name). `RefreshSignInAsync` is not recorded.
- `SlotterSignInManager` also overrides `PasswordSignInAsync`, `TwoFactorAuthenticatorSignInAsync`, `TwoFactorRecoveryCodeSignInAsync` and `ExternalLoginSignInAsync` and records `SignInFailed` (wrong password, wrong code, not allowed) and `LockedOut` from the result, so the 2FA and external login pages need no change.
- `Login.razor` records failures that happen before a user is found (unknown user, LDAP rejected) and LDAP lockouts through `RecordSignInFailedAsync`/`RecordLockedOutAsync`. Entered user name in details; no password, no code.
- `SlotterUserManager.CreateAsync` inside a caller-owned transaction does not record (the recorder's connection would wait on the caller's write lock) and logs a warning; such a caller records `AccountCreated` after its commit. No production path uses it.
- `UnhandledExceptionRecorder` middleware, registered after `UseExceptionHandler`, records `System.UnhandledException` (path, exception type, request id of the error page) and rethrows. The exception handler (production) or the developer exception page (development) logs the stack trace and renders the response. Aborted requests are not recorded.

### D5 Localized display
Resx key `Event_<Category>_<Type>` holds a template with named placeholders, e.g. `{Actor} added {Subject} to role {Role}.`. `EventText.Format` replaces `{Actor}`, `{Subject}` and detail keys; unknown placeholders stay as-is. Unknown types fall back to `<Category>.<Type>`. Detail keys have resx labels `EventDetail_<Key>` for the expanded view.
- Alternative: store the English message. Rejected: German users would see English; old entries could not be retranslated.

### D6 Query
`EventLogQueryService.SearchAsync(actor, EventFilter, page, pageSize)` checks `ViewEventLog`, converts local dates to a UTC range `[from 00:00 local, to+1 00:00 local)`, applies filters (user: `ActorUserId == id || (SubjectType == User && SubjectId == id)`; minimum level; category), orders by `OccurredAt desc, Id desc`, returns page and total count.
- User filter selects existing users through an autocomplete (min. 2 characters, max. 20). Matching is shared with the role member search (`UserSearch`).

### D7 Retention
`EventLogOptions` (`EventLog:RetentionDays`, default 90, `[Range(1, 3650)]`, `ValidateOnStart`). `EventLogRetentionService : BackgroundService` runs once at startup, then every 24 hours (`PeriodicTimer`, `TimeProvider`), deleting with `ExecuteDeleteAsync` where `OccurredAt < now − RetentionDays`. Logs the number of deleted rows to `ILogger`; no event (avoids self-noise).
- Alternative: retention editable in the UI. Rejected for now: needs a settings store; no other runtime setting exists yet. Operators change it in configuration; `IOptionsMonitor` applies it at the next run.

### D8 UI
- `/event-log`, `[Authorize(Policy = Permissions.ViewEventLog)]`.
- Filter bar: date range picker, user autocomplete, category multi-select, minimum level select, reset button. Filter changes reload page 1.
- `MudTable` with `ServerData`, page size 50, columns time, level (chip with color), category, text, actor, affected object; row click expands details (key/value list).
- `AdminNavGroup` entry with icon `ReceiptLong`.

### D9 Permission
`Permissions.ViewEventLog` added to `Permissions.All` with resx keys. Administrators hold it implicitly (decision 014).

## Risks / Trade-offs

- [Events of deleted users cannot be filtered by user, the autocomplete finds only existing users] → Names stay visible in the list; filter by time range instead.
- [Failed sign-ins for arbitrary user names fill the table] → Retention limits growth; one row per attempt is small. Rate limiting is a separate topic.
- [Personal data (user names) kept in events] → Bounded by retention; documented in the decision.
- [An event is lost if the process stops between the operation and recording] → Accepted; the technical log still has the operation's own log lines where they exist.
- [Rolling file lost without volume] → Same as `app.db`: operators mount `Data/`. Documented.
- [Parallel resources change touches `Permissions.cs`, `AdminNavGroup.razor`, resx, migration snapshot, decision number] → Rebase before merge; regenerate the migration if the snapshot conflicts.

## Migration Plan

- Migration `AddEventLog` creates the table and indexes. No data migration.
- `Logging` section replaced by `Serilog:MinimumLevel`; `Serilog` section added with defaults. Docker: `Data/` volume also holds `logs/`.
- Rollback: previous version ignores the table; drop it manually if needed.
