## Context

Account deletion runs `IUserDeletionParticipant`s in one transaction (`UserAdminService.DeleteAsync`). Foreign keys set users to null on bookings, blocked times, events and history; registrations cascade. The event log stores actor and subject names as text and has automatic retention (`EventLogRetentionService`). Accounts have no creation or activity time. Local wall-clock times use `OpeningHours:TimeZone` (`LocalClock`).

## Goals / Non-Goals

**Goals:** manual cleanup of old personal data per data type, anonymization that keeps usage statistics, account deletion that leaves no personal data behind, a service a scheduled job can call later.

**Non-Goals:** scheduled cleanup and its configuration, export of a person's data, cleanup of files outside the database, configurable defaults.

## Decisions

### D1 Anonymize instead of delete where data feeds statistics
Bookings and registrations carry usage data (resource, interval, options, price, status, fee, completion). Anonymizing removes every link to a person and every free-text field (note, attribute values, answers, cancellation reason, booking history) and keeps the rest. Anonymized records show the existing "deleted user" label; a second label ("anonymized") would add a state without a use. History is deleted rather than stripped because its field values can hold the same personal data as the note. Alternative rejected: pseudonymization with a stable id per person; it allows re-identification through the remaining data and is still personal data.

### D2 Data model
- `ApplicationUser.CreatedAt` (UTC, not null) and `LastActivityAt` (UTC, nullable). The migration gives existing rows `CreatedAt` 2026-12-06 as column default (a constant; SQLite cannot add a column with a computed default, and the project avoids SQL in migrations), so no account counts as inactive right after an update.
- `EventRegistration.UserId` becomes nullable, FK `SetNull`. The unique index (EventId, UserId) stays; SQLite allows several nulls.
- Migration `AddDataCleanup`. No table for cleanups; the event log records them.

### D3 Activity tracking
`SlotterSignInManager.SignInWithClaimsAsync` sets `LastActivityAt`. Middleware `ActivityTracking` after authentication updates it for authenticated requests with `ExecuteUpdate … WHERE LastActivityAt IS NULL OR LastActivityAt < today`, guarded by a memory cache entry per user and day, so each account causes at most one write per day per process. Blazor circuits start with an HTTP request, so interactive use counts. Persistent cookies (14 days sliding) would otherwise hide active users.

### D4 Service and rules
`Slotter/DataCleanup`:
- `DataCleanupRules` (no EF Core): cutoff validation (not after today; accounts at least 30 days back), conversion of the cutoff date to the local start of day and to UTC (first valid time if a daylight saving switch skips midnight), allowed modes per section.
- `DataCleanupService.PreviewAsync(section, mode, cutoff)` returns a count; `RunAsync(actor, section, mode, cutoff)` checks "Clean up data" and the section's further permission (accounts: "Manage users", event log: "View event log"), runs in one transaction and returns the count. `PermittedSectionsAsync` lists the sections for the page. A later job calls the internal `RunAsSystemAsync` without actor; the event log entry then has no actor.
- Sections: `Accounts`, `Bookings`, `Events`, `BlockedTimes`, `EventLog`; modes `Anonymize`/`Delete` (accounts: keep/delete owned data).
- Local fields (booking end, event end, blocked time end) compare against the local cutoff; UTC fields (activity, event log time) against the cutoff in UTC.

### D5 Shared anonymizers
`BookingAnonymizer` and `RegistrationAnonymizer` (bulk `ExecuteUpdate`/`ExecuteDelete` on a given context) are used by the cleanup and by the account deletion participants, so both paths remove the same fields. `EventLogDeletionParticipant` nulls actor and subject names of the deleted account and keeps its id; the event log page shows "deleted user" when an id has no name. New entries store a `UserId` detail next to `UserName`; the participant empties `UserName` where `UserId` matches or, for older entries and typed names, where it equals the current name ignoring case (`json_extract` on the JSON column). Names an account had before a rename stay in entries written before this change. Event changes in the log name the responsible field without values; older "Responsible: a → b" values naming the account become "Responsible". The "account deleted" entry is recorded without name. Member lists in role details hold counts, not names.
- Event history (`EventChanges`) stores the responsible user as id and resolves names when shown; an unknown id shows "deleted user". `EventHistoryDeletionParticipant` replaces the account's name in entries written before with its id.
- Self-service deletion (`DeletePersonalData`) goes through `UserAdminService.DeleteOwnAccountAsync`, so the participants run there too, with owned data kept.
- Bookings of the deleted account that have not started are deleted in both modes: they hold no usage yet and would block resources nobody uses. Upcoming registrations are deleted for the same reason.

### D6 Inactive accounts
The cleanup selects accounts by `COALESCE(LastActivityAt, CreatedAt) < cutoff`, excluding the actor, members of `Administrator` (the "at least one administrator" rule cannot fail then) and accounts the actor may not manage (`CanManageAccountAsync`, as in single deletion). It deletes them through the deletion core of `UserAdminService` (participants + `UserManager.DeleteAsync`) inside the cleanup transaction and records "account deleted" per account. Each account runs the participants separately; batching across accounts is left until a cleanup gets slow.

### D7 Bulk deletes
Bookings, blocked times and event log entries use `ExecuteDelete`; cascades remove items, values and history. Deleting events first deletes their bookings (FK is `SetNull`, D2 of decision 032), then the events; registrations, history and blocked times cascade. Event bookings are excluded from the bookings section; they go with their event: deleted with it, or anonymized with "events → anonymize". Name, description and cancellation reason of events stay; staff write them, not participants.

### D8 Event log
Type `System.DataCleanedUp`, category System, details: section, mode, cutoff (date), count. Recorded after commit through `IEventRecorder`.

### D9 Page
`/data-cleanup` (`DataCleanupPage.razor`), five cards with date picker, mode radio and count; the result message names the number of records, not the section. Counts reload on input change (300 ms debounce) and after each run. Confirmation through a MudBlazor dialog. Nav entry in `AdminNavGroup` with permission `CleanUpData`.

## Risks / Trade-offs

- [Wrong cutoff deletes too much] → preview count, confirmation naming the count, default one year ago, future dates rejected.
- [Large deletes lock SQLite] → one statement per table; the page is for occasional use.
- [Activity write per request] → memory cache limits it to one write per account and day.
