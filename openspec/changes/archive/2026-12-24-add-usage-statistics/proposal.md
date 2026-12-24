# Proposal

## Why

Staff cannot see how much resources are used. Planning opening hours and purchases needs booked hours, revenue and option usage per resource and per resource group.

## What Changes

- New permission "View statistics" (category "Resources").
- New page `/statistics` with a navigation entry under "Resources".
- The user selects a period (default: the last 30 days up to today) and a scope: all resources, one resource group or one resource.
- Measures: number of bookings, booked hours and revenue per resource, summed per group and in total.
- Charts: booked hours over the period, booked hours per weekday, and a breakdown by a selectable dimension.
- Dimensions: options, booking attributes and booking fields of type select or checkbox, and user attributes that the operator enables for statistics (`Users:Attributes:<n>:Statistics`, default off, so identifiers such as student numbers stay out). Each can be used as breakdown and as filter (e.g. booked hours per department, or only bookings with material "PLA").
- Period, scope, filters and breakdown are kept in the URL, so a view can be bookmarked and shared.
- CSV export of the counted bookings with the dimension values, for own analyses. No names, user names, email addresses, notes or text answers.
- Statistics count bookings that are not cancelled and start in the period. Revenue is the booked price, independent of the payment status.
- Read-only. No new stored data, no migration.

## Capabilities

### New Capabilities

- `usage-statistics`: which bookings count, measures per resource, group and total, period, dimensions, filters, export and the permission.
- `usage-statistics-ui`: the statistics page with period, scope, filters, table, charts, shareable URL, export button, navigation entry and localization.

### Modified Capabilities

None.

## Impact

- New permission constant, resx entries (en, de), navigation entry.
- New read-only query service over bookings, booking option values and resources.
- New page with MudBlazor charts and a download endpoint for the CSV export.
- Out of scope: saved, named statistics pages; utilization relative to opening hours; event registration fees.
- Docs: data inventory in `docs/get-started/privacy.md` (export contains user attribute values); new feature page `docs/features/statistics.md`, README feature list, `docs/index.md` card, `docs/features/index.md` table.
- New configuration key `Users:Attributes:<n>:Statistics` (documented in `docs/get-started/configuration.md`).
- No schema change. Permissions are stored as role claims; administrators hold every permission.
