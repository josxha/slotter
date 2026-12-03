# Design

## Context

Blazor Web App (.NET 10, Interactive Server), MudBlazor, EF Core on SQLite, ASP.NET Core Identity (`docs/decisions.md` 001–010). No domain entities, roles or tests yet. Identity uses `AddIdentityCore` without roles; routes use `AuthorizeRouteView`. UI strings live in `Resources/AppStrings(.de).resx`.

## Goals / Non-Goals

**Goals:**
- Domain rules (validation, effective hours, interval check) testable without database or UI.
- Calculation API reusable by resources and bookings.
- Access check that role management can take over without changing pages.

**Non-Goals:**
- Slot length, booking validation, resource assignment, REST API, recurring exceptions, public holiday import.

## Decisions

### D1 Time windows instead of a slot grid
Store open windows per weekday (`DayOfWeek`, start minute, end minute, 0–1440). Closed time = no window.
- Why: matches how staff state hours; slot length stays with resources.
- Rejected: Booked's gap-free 00:00–24:00 grid of bookable/blocked slots (models closed time, couples hours to slot length).
- Minutes as `int`, because `TimeOnly` cannot hold 24:00.

### D2 Exceptions replace the whole day
Date range (inclusive), closed or own windows, replaces weekly windows on covered dates. No overlap within a schedule.
- Rejected: additive/subtractive exceptions (ambiguous merge rules).

### D3 Parent limit as intersection on read
Nullable self reference `ParentScheduleId`. Effective hours = own ∩ parent's effective hours, recursive, computed on read. Child windows outside the parent's weekly windows are saved with a hint.
- Why: parent changes (holiday, shorter hours) apply to children without re-validation.
- Rejected: rejecting such saves (parent edits would require editing all children first; parent exceptions cannot be checked completely).
- Cycle check on save walks the parent chain.

### D4 One installation time zone
Setting `OpeningHours:TimeZone` (IANA id, default `Europe/Berlin`). Stored values are local dates and times; the interval check takes local `DateTime`.
- Why: the legacy system tied time zones to the UI language, which caused errors.
- Rejected: zone per schedule (no need).

### D5 Code structure
- `Slotter/OpeningHours/` (no EF/UI dependencies): `OpeningHoursSchedule`, `WeeklyTimeWindow`, `OpeningHoursException`, `TimeWindow` (intersection, merge), `ScheduleValidator` (error codes, hints), `OpeningHoursCalculator` (`GetDay`, `IsWithinOpeningHours`).
- `OpeningHoursService` (scoped, `IDbContextFactory<ApplicationDbContext>`): load one schedule with its parent chain, `IsWithinOpeningHoursAsync(id, start, end)`, validate incl. uniqueness and cycles, save, delete with usage check in one transaction.
- `ScheduleGraph`: descendants and parent candidates, shared by validator and UI.
- Error codes map to resx keys in the UI; the domain is culture-free.
- Entities are EF entities directly. Windows and exceptions cascade on delete; parent FK `Restrict` as second guard.

### D6 Persistence
Tables `OpeningHoursSchedules` (Id, Name, NormalizedName unique, ValidFrom, ValidUntil, ParentScheduleId), `OpeningHoursWeeklyWindows` (Id, ScheduleId, DayOfWeek, StartMinute, EndMinute), `OpeningHoursExceptions` (Id, ScheduleId, StartDate, EndDate, Reason, IsClosed), `OpeningHoursExceptionWindows` (Id, ExceptionId, StartMinute, EndMinute). Migration `AddOpeningHours`. Save replaces windows and exceptions of the schedule in one transaction.

### D7 Access control
- `AddRoles<IdentityRole>()`; role tables already exist in the Identity schema.
- `Slotter/Authorization/Permissions.cs` with `ManageOpeningHours`; one policy per permission, for now requiring role `Administrator`. Pages use `[Authorize(Policy = …)]`, nav uses `AuthorizeView Policy=…`.
- Startup creates role `Administrator` and adds it to accounts listed in `Authorization:Administrators` (add only, never remove). Match by user name and login method; local accounts need a confirmed email. Email is not unique and can be claimed by any local account, so it is not used.
- Rejected: hard-coded admin user, no protection.

### D8 UI
- Routes `/opening-hours`, `/opening-hours/new`, `/opening-hours/{id:int}`.
- Form: name, parent (excluding itself and descendants), validity dates, weekday grid (open switch, 24 h time pickers, add/remove window, copy to other days), exceptions table with dialog, week preview of the saved state with week navigation.
- Delete with MudMessageBox confirmation. Errors at the field plus snackbar; hints as warning alert after save.

### D9 Tests
xUnit project `Slotter.Tests` in `Slotter.slnx`. Unit tests for validator and calculator per spec scenario; service tests on SQLite in-memory for uniqueness, cycles and delete. UI scenarios checked manually.

## Risks / Trade-offs

- [Intersection hides why a lab is closed] → preview shows the parent's exception reason.
- [Exceptions cannot be layered] → overlap rejected with the conflicting exception named.
- [Configured admins are a stopgap] → documented in `docs/decisions.md`; replaced by role management.
- [Concurrent edits of one schedule: last write wins] → documented in `docs/decisions.md` (013).

## Migration Plan

New tables only. Rollback: revert the migration. After deployment set `Authorization__Administrators__0__UserName` (and `__LoginMethod` = `Password` for a local account) for at least one account and restart. The role is assigned only at startup; the user signs in again to receive it.

## Legacy rule mapping

| Legacy rule (Booked analysis) | Here |
|---|---|
| UC01-R01 gap-free 00:00–24:00 grid | Dropped (D1) |
| UC01-R02 several windows via blocked slots | Kept as several windows per weekday |
| UC01-R03 one grid for all days or 7 grids | Windows per weekday, "copy to" in UI |
| UC01-R04 time zone per layout | One installation time zone (D4) |
| UC01-R05/R06 custom slots | Not applicable; exception overlap rejected |
| UC01-R07 validity period | Kept, inclusive dates |
| UC01-R08/R09 reservation start/end vs. slots | Deferred to bookings (interval check provided) |
| UC01-R10/R11 one default schedule | Dropped |
| UC01-R12 delete moves resources | Delete only when unused |
| UC01-R13 resource belongs to one schedule | Deferred to resources |
| UC01-R14 no relation between schedules | Parent limit (D3) |
| UC01-R15 no exceptions over weekly grid | Date exceptions (D2) |
| UC01-R16 week start/visible days | Dropped (calendar display) |
| UC01-R17 not changeable via API | No API in scope |

## Open Questions

- Show opening hours to anonymous visitors? Can be added later on top of the calculator.
