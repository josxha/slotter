# Data Model: Manage Opening Hours

## Schedule (table `Schedules`)

| Field | Type | Rules |
|---|---|---|
| Id | int | key |
| Name | string(100) | required, unique case-insensitive (FR-002) |
| Description | string(500)? | |
| ValidFrom | DateOnly? | inclusive (FR-006) |
| ValidTo | DateOnly? | inclusive, ≥ ValidFrom |
| ParentId | int? | FK Schedules, delete restricted (FR-010, FR-017); no cycles (FR-013) |
| Version | int | concurrency check (FR-020) |
| WeeklyWindows | owned list of WeeklyWindow (table `ScheduleWeeklyWindows`) | FR-003..FR-005 |
| SeasonalPeriods | list of SeasonalPeriod | cascade delete |
| Overrides | list of DateOverride | cascade delete |

## SeasonalPeriod (table `SeasonalPeriods`)

| Field | Type | Rules |
|---|---|---|
| Id | int | key |
| ScheduleId | int | FK, cascade |
| Name | string(100) | required |
| StartDate, EndDate | DateOnly | inclusive, End ≥ Start; no overlap within schedule (FR-007a) |
| WeeklyWindows | owned list of WeeklyWindow (table `SeasonalPeriodWindows`) | FR-003..FR-005 |

## DateOverride (table `DateOverrides`)

| Field | Type | Rules |
|---|---|---|
| Id | int | key |
| ScheduleId | int | FK, cascade |
| StartDate, EndDate | DateOnly | inclusive, End ≥ Start; no overlap within schedule (FR-009) |
| Reason | string(200)? | |
| Windows | owned list of DayWindow (table `DateOverrideWindows`) | empty = closed |

## WeeklyWindow / DayWindow (owned)

WeeklyWindow = DayOfWeek + window; DayWindow = window only.

| Field | Type | Rules |
|---|---|---|
| DayOfWeek | DayOfWeek | WeeklyWindow only |
| StartMinute | int | 0–1435, multiple of 5 |
| EndMinute | int | 5–1440, multiple of 5, > StartMinute; no overlap per day (FR-004) |

## Derived: DayHours

`Date`, `Windows` (list of start/end minutes), `Source` (Closed by validity, Override, Seasonal
period, Base hours, Parent), `Reason` (override reason, period name or parent name).
Order of evaluation: FR-014.
