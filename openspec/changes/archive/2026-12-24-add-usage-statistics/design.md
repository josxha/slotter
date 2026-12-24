# Design

## Context

Bookings store resource, local start and end, prices per hour and day, selected option values (`BookingValue`), booking attribute values and booking field values as snapshots. User attributes are stored per account (`UserAttributeValue`). Payment status is the newest `Payment` entry. Resource groups are referenced by `Resource.ResourceGroupId`; bookings of a deleted resource are deleted with it. Permissions are role claims; a new permission needs no migration.

## Goals / Non-Goals

**Goals:**
- One query service that computes all measures for period, scope and filters, usable by the page, the export endpoint and service-level acceptance steps.
- Acceptable speed for a few years of bookings of one installation (tens of thousands of rows).

**Non-Goals:**
- Pre-aggregated tables or caches.
- Saved statistics pages (the URL covers sharing).

## Decisions

### 1. Load counted bookings, aggregate in memory

`UsageStatisticsService.GetAsync(userId, query)` loads the counted bookings of the scope (id, resource, start, end, prices, option values, select/checkbox attribute and field values, user id) with `AsNoTracking`, then the attribute values of the booked-for users, and aggregates in a pure class `UsageStatisticsCalculator` (`Slotter/Statistics`, no EF Core) that is unit-tested.

- Alternative: SQL `GROUP BY` per measure. Rejected: totals use `BookingPrice.For` with rounding per booking, intervals depend on the period length, "Other" and text normalization would be duplicated in SQL; many round trips.
- Volume: one row per booking plus its values. For 50 000 bookings this is a few MB, acceptable for a staff page. Revisit with a SQL path if needed.

### 2. Permission check in the service

The service checks `View statistics` through `PermissionStore` (like other services) and throws the existing unauthorized exception. The page has `[Authorize(Policy = Permissions.ViewStatistics)]`; the export endpoint `GET /statistics/export` uses the same policy.

### 3. Dimension keys

A dimension is identified by a key that is stable in URLs: `option:<optionId>`, `attribute:<key>`, `field:<fieldId>`, `user:<key>`. Option values are grouped by `BookingValue.ValueName` within `OptionName` matched by the current option's name or a value of that option (`ValueId`); bookings of resources with the option and no value count as "No value". Attribute and field values are grouped by stored value; display uses the current choice label, else the stored label. Checkbox values show "Yes"/"No".

### 4. Query in the URL

Query parameters `from`, `to`, `group`, `resource`, `breakdown`, and `f=<dimension>:<value>` (repeatable), read with `[SupplyParameterFromQuery]` and written with `NavigationManager.NavigateTo(..., replace: true)`. Unknown ids or values are dropped.

### 5. Charts

MudBlazor `MudChart`: line chart (hours over time), bar chart (weekday), donut chart (breakdown). Each chart has a table of its values below it (collapsed `MudExpansionPanel`) so values are readable as text and testable.

### 6. CSV export

Minimal API endpoint writes the CSV into memory and returns it as a file (UTF-8 with BOM for spreadsheet programs, `;` separator in German, `,` in English, quoted per RFC 4180). Columns follow the spec. Rows come from the same loaded data as the page. Text cells that start with `=`, `+`, `-`, `@`, tab or carriage return get a leading apostrophe, so spreadsheet programs do not run user-entered values as formulas.

### 7. Intervals

Day for up to 92 days, ISO week (Monday) up to 2 years (731 days), then month. Rule lives in `UsageStatisticsCalculator`.

## Risks / Trade-offs

- [User attribute values are current, not at booking time] → stated in the spec; storing snapshots would need a migration and is out of scope.
- [Export contains user attribute values that may identify people together with start times] → user attributes count only when the operator sets `Statistics` on their definition (default off), so identifiers such as student numbers are excluded unless enabled; no names or contact data; permission required; listed in the data inventory.
- [Large periods load many rows] → in-memory aggregation is linear in the number of bookings; the period is limited to valid calendar dates.

## Migration Plan

None. Deploy and grant "View statistics" to roles as needed.
