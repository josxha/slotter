# Proposal

## Why

Operators cannot see what happened in the system: who changed a role, who signed in, or which error occurred. Slotter logs only to the console. The legacy system (Booked Scheduler) wrote a text log on the server that nobody could open in the UI, filter by user, or clean up after a configurable time.

## What Changes

- **Event log** in the database for business events: time, level (information, warning, error), category, event type, acting user, affected object, details.
- **Recorded events** in this change: sign-in (succeeded, failed, locked out), account created, account deleted, role and role member changes, opening hours schedule created, changed and deleted, unhandled server errors.
- **Event log page** in the administration menu: list newest first, paging, filter by time range, user (actor or affected user), category and level, details per entry. Texts in English and German.
- **New permission** "View event log" in the permission catalog. Page and menu entry require it.
- **Retention**: events older than a configured number of days are deleted automatically once a day. Default 90 days.
- **Technical log** as structured JSON lines: console plus a daily rolling file with a configured number of kept files. Not shown in the UI.
- Recording an event never makes the triggering operation fail.
- Out of scope: email delivery events (no email sending exists yet; the event type is reserved), booking filter (no bookings exist yet; affected object is generic so a booking filter can be added), export, viewing the technical log in the UI, changing retention in the UI.

## Capabilities

### New Capabilities
- `event-log`: Recording business events, event data, retention, technical log output.
- `event-log-ui`: Page to view and filter events; permission and navigation entry.

### Modified Capabilities

None. Existing capabilities (`access-control`, `opening-hours-management-ui`) exist only in unarchived changes. Recording events there adds behavior without changing their requirements; the new permission is added through the catalog defined in `access-control` without changing its requirements.

## Impact

- New folder `Slotter/EventLog`: entity, recorder service, query service, retention background service, options.
- Data: new table `EventLogEntries` with indexes on time, category and user; migration `AddEventLog`.
- Callers: `RoleService`, `OpeningHoursService`, `SlotterUserManager`, sign-in pages (`Login.razor`, `ExternalLogin.razor`), global exception handling.
- `Permissions.cs`: `ViewEventLog`; `AdminNavGroup.razor`: entry; resx strings (en, de).
- New dependency: Serilog (`Serilog.AspNetCore`, `Serilog.Sinks.File`, `Serilog.Formatting.Compact`) for JSON console and rolling file output.
- Configuration: `EventLog:RetentionDays`, `Serilog` section; Docker volume for the log directory documented.
- `docs/decisions.md`: new entry (event log in database, technical log as rolling file).
- Tests in `Slotter.Tests`.
- Conflicts possible with the parallel resources change in `Permissions.cs`, `AdminNavGroup.razor`, resx files, migrations snapshot and decision numbering.
