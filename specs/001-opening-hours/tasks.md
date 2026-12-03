# Tasks: Manage Opening Hours

**Input**: Design documents from `/specs/001-opening-hours/`

**Tests**: Required by constitution III; one test per acceptance scenario where automatable.

Format: `[ID] [P?] [Story] Description`

## Phase 1: Setup

- [ ] T001 Create xUnit project `Slotter.Tests/Slotter.Tests.csproj` referencing `Slotter/Slotter.csproj`, add to `Slotter.slnx`
- [ ] T002 [P] Add `Authorization` and `OpeningHours` sections to `Slotter/appsettings.json` and `Slotter/Configuration/AppSettings.cs`

## Phase 2: Foundational

- [ ] T003 Entities `Schedule`, `SeasonalPeriod`, `DateOverride`, `WeeklyWindow`, `DayWindow` in `Slotter/OpeningHours/Entities.cs` (data-model.md: Schedule.Name, Schedule.ValidFrom/ValidTo, Schedule.ParentId, Schedule.Version, SeasonalPeriod.StartDate/EndDate, DateOverride.StartDate/EndDate, WeeklyWindow.StartMinute/EndMinute)
- [ ] T004 [P] `TimeRange` (minute range, overlap, intersection, subtraction, formatting) in `Slotter/OpeningHours/TimeRange.cs`
- [ ] T005 DbSets and mapping (owned collections, unique name with NOCASE collation, restricted parent FK, cascades) in `Slotter/Data/ApplicationDbContext.cs`
- [ ] T006 Migration `AddOpeningHours` in `Slotter/Data/Migrations/`
- [ ] T007 [P] Policy `ManageOpeningHours` and `AdministratorHandler` in `Slotter/Authorization/`, registration in `Slotter/Program.cs`
- [ ] T008 `IDbContextFactory` registration and `OpeningHoursService` skeleton in `Slotter/OpeningHours/OpeningHoursService.cs`
- [ ] T009 [P] Navigation entry "Opening hours" in `Slotter/Components/Layout/NavMenu.razor`

## Phase 3: User Story 1 - Define weekly opening hours (P1) MVP

Independent test: create "Lab" Mon–Thu 12:30–18:30, Fri 12:30–15:30; week view shows these windows.

- [ ] T010 [P] [US1] Tests for base hours in `Slotter.Tests/OpeningHoursCalculatorTests.cs`
- [ ] T011 [P] [US1] Tests for FR-002, FR-004, FR-005 in `Slotter.Tests/ScheduleValidatorTests.cs`
- [ ] T012 [US1] `OpeningHoursCalculator` base hours in `Slotter/OpeningHours/OpeningHoursCalculator.cs`
- [ ] T013 [US1] `ScheduleInput` and `ScheduleValidator` (name, windows) in `Slotter/OpeningHours/`
- [ ] T014 [US1] `SaveAsync`, `ListAsync`, `GetAsync`, `GetWeekAsync` with authorization and concurrency in `OpeningHoursService`
- [ ] T015 [P] [US1] `WeeklyWindowsEditor.razor` in `Slotter/Components/Pages/OpeningHours/`
- [ ] T016 [US1] `Edit.razor` (name, description, base hours), `Index.razor`, `Week.razor`
- [ ] T017 [US1] English and German strings in `Slotter/Resources/AppStrings*.resx`

## Phase 4: User Story 2 - Validity and seasonal periods (P2)

- [ ] T018 [P] [US2] Tests: validity, period replacement, period overlap, override precedence
- [ ] T019 [US2] Calculator: validity and seasonal periods; validator: date ranges, period overlap, warnings outside validity
- [ ] T020 [US2] Editor sections for validity and seasonal periods (remove with confirmation)

## Phase 5: User Story 3 - Override single days (P2)

- [ ] T021 [P] [US3] Tests: closed override, replacement windows, range, overlap, closed weekday opened
- [ ] T022 [US3] Calculator and validator for overrides
- [ ] T023 [US3] Editor section for overrides (remove with confirmation); reason in week view

## Phase 6: User Story 4 - Parent limitation (P3)

- [ ] T024 [P] [US4] Tests: parent closure, intersection, cycle, warning, parent change
- [ ] T025 [US4] Calculator intersection (recursive); validator cycle check and parent warnings
- [ ] T026 [US4] Parent selection in editor; warnings after save

## Phase 7: User Story 5 - Delete a schedule (P3)

- [ ] T027 [P] [US5] Service tests: delete unused, delete parent rejected
- [ ] T028 [US5] `DeleteAsync` returning users of the schedule; confirmation dialog in `Index.razor`

## Phase 8: User Story 6 - View opening hours (P3)

- [ ] T029 [P] [US6] Service test: mutation without permission throws
- [ ] T030 [US6] Hide edit and delete actions without permission in `Index.razor` and `Week.razor`

## Phase 9: Polish

- [ ] T031 Decision entries 011 (opening hours model) and 012 (administrator permission) in `docs/decisions.md`
- [ ] T032 Build without warnings from new code, `dotnet test` green, run quickstart scenarios

## Dependencies

Phase 1 → Phase 2 → US1 → US2, US3 (parallel) → US4 → US5, US6 (parallel) → Polish.

## Parallel Examples

- US1: T010, T011, T015 in parallel.
- US2 and US3 after US1 in parallel.

## Implementation Strategy

US1 is the MVP. Then US2 and US3, then US4; US5 and US6 last. Commit after each phase.
