# Tasks

## 1. Event storage and recording

- [x] 1.1 Add `Slotter/EventLog`: `EventLogEntry`, `EventLevel`, `EventCategory`, `EventTypes`, `EventRecord`, `EventActor`, `EventSubject`; configure table `EventLogEntries` with indexes in `ApplicationDbContext`; add migration `AddEventLog`; verify `dotnet build` and that the migration creates the table and four indexes
- [x] 1.2 Implement `IEventRecorder`/`EventRecorder` (own context, swallow and log failures, mirror to `ILogger`, request id); register in `Program.cs`; verify with tests: event stored with snapshot names, failing context does not throw and logs an error
- [x] 1.3 Add `EventLogOptions` (`EventLog:RetentionDays`, default 90, range 1–3650, validate on start) and `EventLogRetentionService`; verify with tests: entries older than retention deleted, younger kept (fake `TimeProvider`), retention 0 fails options validation

## 2. Technical log

- [x] 2.1 Add Serilog packages; configure `UseSerilog` from configuration with compact JSON console and daily rolling file `Data/logs/slotter-.json`, 30 files; add `Serilog` section to `appsettings.json`; verify the app starts and writes a JSON line to the file
- [x] 2.2 Add decision entry to `docs/development/decisions.md` (event log in database, technical log as rolling file, retention, personal data, `Data/` volume); verify entry follows the format in the file

## 3. Recording in features

- [x] 3.1 `RoleService`: record role created, renamed, permissions changed, deleted, member added, member removed instead of `logger.LogInformation`; verify with `RoleServiceTests` assertions on stored events
- [x] 3.2 `OpeningHoursService`: add actor parameter to `SaveAsync`/`DeleteAsync`, update pages, record created, changed, deleted; verify with opening hours service tests
- [x] 3.3 `SlotterUserManager`: record account created and deleted with login method; verify with `FirstAccountTests`-style tests
- [x] 3.4 Add `SlotterSignInManager` recording sign-in succeeded with method; record sign-in failed and locked out in `Login.razor`, `ExternalLogin.razor`, 2FA pages without secrets; verify with a test for `SignInWithClaimsAsync` and a manual sign-in with wrong password
- [x] 3.5 Add `UnhandledExceptionRecorder` middleware that records and rethrows, inside the exception handler or developer exception page; verify with a test that an exception produces an Error event with path and request id and no stack trace

## 4. Event log page

- [x] 4.1 Add `Permissions.ViewEventLog` to the catalog with resx keys (en, de); verify `PermissionTests` cover the new policy
- [x] 4.2 Implement `EventLogQueryService` (permission check, local date range to UTC, user/category/level filters, paging, total count) and `EventText` formatting; verify with tests for each filter, date boundaries in Europe/Berlin, and German/English text
- [x] 4.3 Add page `/event-log` (filter bar, server-side `MudTable`, expandable details, empty message) and `AdminNavGroup` entry; add resx strings for page, categories, levels, event templates and detail labels (en, de); verify manually: list, filters, paging, German texts, entry hidden without permission, access denied page

## 5. Integration

- [x] 5.1 Run `dotnet test` and verify all tests pass
- [x] 5.2 Update `AGENTS.md` with the rule that new features record business events through `IEventRecorder`; verify the rule is present
