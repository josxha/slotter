# Tasks

## 1. Permission and service

- [x] 1.1 Add `Permissions.ViewStatistics` to `All` and category "Resources" with resx `Permission_ViewStatistics(_Description)` (en, de); verify with `PermissionsTests`
- [x] 1.2 Add `UsageStatisticsCalculator` (counted bookings, measures, sums, intervals, weekdays, dimensions, "No value", "Other", filters); verify with `UsageStatisticsCalculatorTests` covering each spec scenario of usage-statistics
- [x] 1.3 Add `UsageStatisticsService` (permission check, period validation and default, loading, dimension list); verify with `UsageStatisticsServiceTests` (database)
- [x] 1.4 Add CSV writer and `GET /statistics/export`; verify with `UsageStatisticsExportTests` (columns, no personal contact data, localization, authorization over HTTP)
- [x] 1.5 Bind usage-statistics scenarios with service steps and list them in `covered-scenarios.txt`; verify by running those scenarios
- [x] 1.6 Add `Statistics` to user attribute definitions; only enabled attributes become dimensions and export columns; verify with `UsageStatisticsServiceTests`, bind "User attribute not enabled for statistics"; document the key in `docs/get-started/configuration.md`

## 2. Page

- [x] 2.1 Add page `/statistics` with period, scope, filters, table, charts, export button and URL state; resx (en, de); verify with bUnit `StatisticsPageTests`
- [x] 2.2 Add navigation entry under "Resources"; verify with `NavMenuTests`
- [x] 2.3 Bind usage-statistics-ui scenarios with browser steps and list them in `covered-scenarios.txt`; verify by running those scenarios
- [x] 2.4 Take screenshots for the pull request (1×, demo data) and commit them to `pr-screenshots`

## 3. Documentation

- [x] 3.1 Add `docs/features/statistics.md` with screenshot and spec links; update README feature list, `docs/index.md` card and `docs/features/index.md` table; verify with the docs build in strict mode
- [x] 3.2 Add the export to the data inventory in `docs/get-started/privacy.md`
- [x] 3.3 Add decision "Usage statistics aggregated in memory" to `docs/development/decisions.md`

## Workflow follow-up

- AI review and fixes, the person tries the pull request and confirms.
- Archive the change (`/openspec-archive-change`), update spec links in docs to `openspec/specs/`, then mark ready.
