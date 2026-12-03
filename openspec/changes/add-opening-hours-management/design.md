# Design

## Context

Slotter is a Blazor Web App (.NET 10, Interactive Server) with MudBlazor, EF Core on SQLite and ASP.NET Core Identity (see `docs/decisions.md` 001–010). There are no domain entities, no roles and no tests yet. Identity is registered with `AddIdentityCore` without roles; routes already use `AuthorizeRouteView`. All UI strings live in `Resources/AppStrings(.de).resx`.

The legacy system's behavior was analysed before this change. Its rules are mapped to this design in the table at the end.

## Goals / Non-Goals

**Goals:**
- A small, framework-free domain model whose rules (validation, effective hours, interval check) are unit-testable without a database or UI.
- A calculation API that bookings and resources can reuse unchanged.
- An access check that role management can later take over without touching the pages.

**Non-Goals:**
- Slot grids or slot length (resource concern), booking validation itself, resource assignment, REST API, recurring exceptions (e.g. "every year on May 1"), public holiday import.

## Decisions

### D1 Time windows instead of a full-day slot grid
Opening hours are stored as open windows per weekday (`DayOfWeek`, start minute, end minute; 0–1440). Closed time is the absence of windows.
- Why: matches how staff describe hours ("12:30–13:15 and 13:45–18:30"), needs no blocked filler slots, and keeps slot length independent (it belongs to resources).
- Alternative: Booked's gap-free 00:00–24:00 grid of bookable/blocked slots. Rejected: forces modelling closed time and couples hours to slot length.
- Minutes as `int` instead of `TimeOnly` because `TimeOnly` cannot represent 24:00.

### D2 Exceptions replace the whole day
An exception covers a date range (inclusive) and is either closed or has its own windows; on covered dates it replaces the weekly windows completely. Exceptions of one schedule must not overlap.
- Why: simple mental model ("on this day the hours are …"), no ambiguous merge of additive/subtractive rules.
- Alternative: additive/subtractive exceptions (e.g. "additionally closed 14:00–15:00"). Rejected for now; can be expressed by entering the remaining windows.

### D3 Parent limit as intersection at calculation time
`ParentScheduleId` (nullable, self reference). Effective hours = own hours ∩ parent's effective hours, computed on read and recursively. Saving a child whose weekly windows exceed the parent's weekly windows is allowed but returns hints.
- Why: a later change of the parent (new holiday, shorter building hours) immediately limits all children without re-validating or blocking edits of the parent.
- Alternative: reject saves when the child exceeds the parent. Rejected: editing the parent would then require editing all children first, and date exceptions of the parent could never be checked completely.
- Cycle check on save walks the parent chain. Depth is small (expected ≤ 3), so no caching.

### D4 Single installation time zone
New setting `OpeningHours:TimeZone` (IANA id, default `Europe/Berlin`) bound into `AppSettings`. Stored values are local wall-clock dates and times; the interval check takes `DateTime` values in that local time. Conversion from UTC (later, for bookings) uses this zone.
- Why: the legacy system tied time zones to the UI language and caused errors; the lab has one location.
- Alternative: zone per schedule (legacy `layouts.timezone`). Rejected: no use for multiple zones.

### D5 Code structure
- `Slotter/OpeningHours/` (domain, no EF/UI dependencies): `OpeningHoursSchedule`, `WeeklyTimeWindow`, `OpeningHoursException`, `TimeWindow` (value type with intersection/merge), `ScheduleValidator` (returns error codes and hints), `OpeningHoursCalculator` (`GetDay(schedule, date)`, `IsWithinOpeningHours(schedule, start, end)`), working on an in-memory schedule graph with parents loaded.
- `Slotter/OpeningHours/OpeningHoursService.cs`: application service using `ApplicationDbContext`; loads schedules with windows, exceptions and parents; runs the validator incl. uniqueness and cycle checks; saves; deletes with usage check. Registered as scoped. Uses `IDbContextFactory<ApplicationDbContext>` as recommended for Blazor Server components.
- Validation errors are codes mapped to resx keys in the UI, so the domain stays culture-free.
- Entities are EF entities directly (no separate persistence model) to stay proportional to the app size. Owned collections: windows and exceptions cascade on delete; parent FK `OnDelete(Restrict)` as a second guard behind the service check.

### D6 Persistence
Tables `OpeningHoursSchedules` (Id, Name, NormalizedName unique index, ValidFrom, ValidUntil, ParentScheduleId), `OpeningHoursWeeklyWindows` (Id, ScheduleId, DayOfWeek, StartMinute, EndMinute), `OpeningHoursExceptions` (Id, ScheduleId, StartDate, EndDate, Reason, IsClosed), `OpeningHoursExceptionWindows` (Id, ExceptionId, StartMinute, EndMinute). `DateOnly` columns are supported by the SQLite provider. Migration `AddOpeningHours`, plus Identity roles migration (D7) in the same migration if the model change is combined.
- Saving replaces the window and exception collections of the edited schedule (delete + insert) inside one transaction; simpler than diffing and sizes are tiny.

### D7 Access control
- `AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>()`; the `AspNetRoles`/`AspNetUserRoles` tables already exist in the Identity schema.
- Permission constants in `Slotter/Authorization/Permissions.cs` (`ManageOpeningHours`) and one policy per permission. For now the policy requires role `Administrator`. Pages use `@attribute [Authorize(Policy = Permissions.ManageOpeningHours)]`, the nav entry uses `AuthorizeView Policy=…`.
- Startup seeding: role `Administrator` is created if missing; accounts whose email is in `Authorization:AdministratorEmails` get the role (only added, never removed). Role claims refresh on next sign-in or revalidation.
- Why: role management (next use case) can map permissions to roles without changing pages. Alternative: a hard-coded admin user or no protection. Rejected: insecure or not testable.

### D8 UI
- Route `/opening-hours` (list, MudTable) and `/opening-hours/new`, `/opening-hours/{id:int}` (form). Kebab-case per decision 006.
- Form: MudTextField name, MudSelect parent (excluding itself and its descendants), two MudDatePickers, a weekday grid (MudSwitch open/closed, rows of two MudTimePickers 24h, add/remove window, "copy to…" menu), exceptions as MudTable with an inline dialog, and a week preview (MudSimpleTable, previous/next week buttons) of the saved state.
- Delete via MudMessageBox confirmation.
- Errors from the service are shown at the field (`MudForm` errors) and as a snackbar summary; hints as MudAlert warnings after save.

### D8a Tests
New xUnit project `Slotter.Tests` referencing `Slotter`, added to `Slotter.slnx`. Unit tests for validator and calculator follow the spec scenarios; service tests run against SQLite in-memory to cover uniqueness, cycle and delete rules. UI behavior is checked manually against the UI scenarios.

## Risks / Trade-offs

- [Intersection hides why a lab is closed] → preview marks days closed by the parent with the parent's exception reason.
- [Exceptions cannot be layered] → overlap is rejected with a clear message; editing the range is required.
- [Seeded admins are a stopgap] → limited to configuration, documented as interim in `docs/decisions.md`; replaced by role management.
- [Recursive parent load] → load all schedules (small table) once per calculation scope.
- [EF `DateOnly` and minute ints in SQLite sort as expected] → covered by service tests.

## Migration Plan

New tables only; no data migration. The migration runs with the usual `dotnet ef database update` / startup procedure. Rollback: revert the migration. After deployment, set `Authorization__AdministratorEmails__0` for at least one account.

## Legacy rule mapping

| Legacy rule (Booked analysis) | Decision here |
|---|---|
| UC01-R01 gap-free 00:00–24:00 grid | Dropped (D1) |
| UC01-R02 several windows via blocked slots | Kept as several windows per weekday |
| UC01-R03 one grid for all days or 7 grids | Replaced: windows per weekday, UI "copy to" |
| UC01-R04 time zone per layout | Changed: one installation time zone (D4) |
| UC01-R05/R06 custom slots, overlap, deletion without reservation check | Not applicable (no custom slot layouts); exception overlap rejected |
| UC01-R07 validity period | Kept, inclusive dates |
| UC01-R08/R09 reservation start/end vs. slots, end in blocked slot | Deferred to resources/bookings (interval check provided) |
| UC01-R10/R11 exactly one default schedule | Dropped (no default concept needed) |
| UC01-R12 delete moves resources | Replaced: delete only when unused |
| UC01-R13 resource belongs to one schedule | Deferred to resources |
| UC01-R14 no relation between schedules | Changed: parent limit (D3) |
| UC01-R15 no exceptions over weekly grid | Changed: date exceptions (D2) |
| UC01-R16 week start/visible days only display | Dropped (display concern of calendar views) |
| UC01-R17 not changeable via API | No API in scope |

## Open Questions

- Should the lab's opening hours be visible to anonymous visitors (e.g. on the home page)? Does not affect this change; a read-only view can be added later on top of the calculator.
- Recurring yearly exceptions and public holiday import: later change if staff find manual entry tedious.
