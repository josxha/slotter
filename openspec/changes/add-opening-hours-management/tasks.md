# Tasks

## 1. Setup

- [x] 1.1 Create xUnit project `Slotter.Tests` referencing `Slotter`, add it to `Slotter.slnx`; verify `dotnet test` runs (0 tests) and `dotnet build` succeeds
- [x] 1.2 Add `OpeningHours:TimeZone` (default `Europe/Berlin`) and `Authorization:Administrators` (user name, login method) to `AppSettings` and `appsettings.json`; verify the app starts and the options bind (unit test on binding)

## 2. Domain model and rules

- [x] 2.1 Implement `TimeWindow` (minutes 0–1440, overlap, intersection, merge of adjacent windows); verify with unit tests for intersection, split by gaps and merge
- [x] 2.2 Implement entities `OpeningHoursSchedule`, `WeeklyTimeWindow`, `OpeningHoursException` (+ exception windows); verify they compile without EF/UI references in `Slotter/OpeningHours`
- [x] 2.3 Implement `ScheduleValidator` (name required/length, window start < end and within day, no overlap per weekday and per exception, validity order, exception reason, exception date overlap, hints for windows outside the parent's weekly hours); verify with unit tests for every validation scenario in `specs/opening-hours/spec.md`
- [x] 2.4 Implement `OpeningHoursCalculator.GetDay` (validity → exception → weekly windows → parent intersection, merged, with exception reason, recursive parents); verify with unit tests for the validity, exception, parent and merge scenarios
- [x] 2.5 Implement `OpeningHoursCalculator.IsWithinOpeningHours` for intervals across days; verify with unit tests for inside, gap and across-midnight scenarios, and a daylight-saving-day test

## 3. Persistence and service

- [x] 3.1 Configure entities in `ApplicationDbContext` (unique `NormalizedName`, cascades, parent FK restrict) and add migration `AddOpeningHours`; verify `dotnet ef migrations add` output and that the app creates the tables on a fresh database
- [x] 3.2 Implement `OpeningHoursService` (list, get with graph, create/update with uniqueness and cycle checks, replace collections in one transaction, delete with usage check, week preview data) and register it; verify with service tests on SQLite in-memory for duplicate name, self/indirect cycle, delete parent rejected, delete unused succeeds
- [x] 3.3 Add decision entry "011 – Opening hours model" (D1–D4) and "012 – Interim administrator role" (D7) to `docs/development/decisions.md`; verify entries follow the file's format

## 4. Access control

- [x] 4.1 Enable Identity roles, add `Permissions.ManageOpeningHours` policy and startup seeding of the `Administrator` role from configuration; verify with a test that a configured email gets the role and others do not, and manually that a non-admin gets the access denied page

## 5. Management UI

- [x] 5.1 Add resx strings (English and German) for navigation, list, form, exceptions, preview, dialogs and all validation/hint codes; verify every key exists in both files (unit test comparing keys)
- [x] 5.2 Add nav entry (only with permission) and list page `/opening-hours`; verify manually against "List schedules" and "Permission" scenarios
- [x] 5.3 Add form page `/opening-hours/new` and `/opening-hours/{id}` with name, parent, validity, weekday windows (add/remove, open/closed, copy to other days) and save with field errors and hints; verify manually against "Create and edit a schedule" scenarios
- [x] 5.4 Add exception editing (dialog, list sorted by start date); verify manually against "Manage exceptions in the form" scenarios
- [x] 5.5 Add week preview with navigation and exception reasons; verify manually against "Preview effective opening hours"
- [x] 5.6 Add delete with confirmation and in-use message; verify manually against "Delete a schedule from the UI"

## 6. Integration check

- [x] 6.1 Run `dotnet build` and `dotnet test` without warnings introduced by this change; run the app, walk through the building/lab example (building 07:00–18:00, lab Mon–Thu 12:30–18:30 and Fri 12:30–15:30 with parent building, holiday) in English and German; verify `openspec validate add-opening-hours-management --strict` passes

- [x] 6.2 Keep `AGENTS.md` up to date with conventions introduced by this change (e.g. permissions, tests); verify the file lists them

## Workflow follow-up

- Review of this proposal by the maintainer before implementation.
- Archive the change after implementation is reviewed and merged.
