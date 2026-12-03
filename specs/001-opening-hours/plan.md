# Implementation Plan: Manage Opening Hours

**Branch**: `sdd/speckit-uc01` | **Date**: 2026-12-03 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/001-opening-hours/spec.md`

## Summary

Schedules with base weekly windows, seasonal periods, date overrides, validity and an optional
parent. A pure calculator derives effective hours per date (FR-014). A service validates and
persists changes and enforces the permission on the server. Blazor pages: list, week view
(all signed-in users), editor (permission "Manage opening hours").

## Technical Context

**Language/Version**: C# 14, .NET 10

**Primary Dependencies**: ASP.NET Core Blazor (Interactive Server), EF Core 10, MudBlazor 9.11

**Storage**: SQLite via EF Core; new migration `AddOpeningHours`

**Testing**: xUnit test project `Slotter.Tests` (calculator unit tests, service tests on SQLite
in-memory)

**Target Platform**: Linux container (existing Dockerfile)

**Project Type**: Web application (single Blazor project)

**Performance Goals**: Week view for one schedule computed in < 100 ms with ≤ 50 schedules

**Constraints**: All texts in en/de; times in one system time zone (FR-021)

**Scale/Scope**: Few dozen schedules; 3 pages, 1 dialog-free editor

## Constitution Check

| Principle | Check | Result |
|---|---|---|
| I English source, bilingual UI | Code/docs English; all strings in `AppStrings.resx` and `.de.resx` | Pass |
| II Server-side authorization | `OpeningHoursService` checks policy `ManageOpeningHours` before every change; pages use `[Authorize]` | Pass |
| III Rules in one place, tested | Validation in `ScheduleValidator`, effective hours in `OpeningHoursCalculator`; xUnit tests per rule | Pass |
| IV Simplicity | No new runtime dependency; test project adds xUnit only | Pass |
| V Safe data changes | Confirm dialogs for delete; delete blocked when in use; EF migration | Pass |

Re-check after design: Pass.

## Project Structure

### Documentation (this feature)

```text
specs/001-opening-hours/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/ui-routes.md
└── tasks.md
```

### Source Code (repository root)

```text
Slotter/
├── Authorization/
│   ├── Policies.cs                    # policy names, registration
│   └── AdministratorHandler.cs        # configured administrators hold all permissions
├── OpeningHours/
│   ├── Entities.cs                    # Schedule, SeasonalPeriod, DateOverride, WeeklyWindow, DayWindow
│   ├── TimeRange.cs                   # minute range, intersection, formatting
│   ├── OpeningHoursCalculator.cs      # effective hours (FR-007, -009, -011, -014)
│   ├── ScheduleValidator.cs           # FR-002..FR-013 checks, warnings
│   ├── ScheduleInput.cs               # editor model
│   └── OpeningHoursService.cs         # load, save, delete, authorization, concurrency
├── Components/Pages/OpeningHours/
│   ├── Index.razor                    # list + delete
│   ├── Week.razor                     # effective hours for a week
│   ├── Edit.razor                     # create/edit
│   └── WeeklyWindowsEditor.razor      # 7-day window editor (base, seasonal)
├── Data/ApplicationDbContext.cs       # DbSets + mapping
└── Data/Migrations/*_AddOpeningHours.cs
Slotter.Tests/
├── OpeningHoursCalculatorTests.cs
├── ScheduleValidatorTests.cs
└── OpeningHoursServiceTests.cs
```

**Structure Decision**: Feature folder `Slotter/OpeningHours/` for domain and service; pages under
`Components/Pages/OpeningHours/`; new test project at repository root, added to `Slotter.slnx`.

## Complexity Tracking

None.
