# Statistics

The statistics page shows how much resources are used: number of bookings, booked hours and revenue per resource, per group and in total. It is under **Statistics** with the permission "View statistics".

![Statistics page with the table per resource and group, usage over time, per weekday and by department](../images/screenshots/statistics.png){ .screenshot }

## Period and scope

The page starts with the last 30 days. Change **From** and **To** for another period, and select all resources, one group or one resource as the scope. Cancelled bookings do not count.

## Charts

- **Booked hours over time**: per day, week or month, depending on the length of the period.
- **Booked hours per weekday**: Monday to Sunday.
- **Breakdown**: booked hours by the values of one choice, e.g. the material of an [option](resource-options.md), a select or checkbox [booking field](booking-fields.md) or a user attribute such as a department. User attributes appear only if the operator [enabled them for statistics](../get-started/configuration.md#user-attributes).

Each chart lists its values as a table below it.

## Filters

Under **Filters**, limit the statistics to some values of the same choices, e.g. only bookings with the material "PETG" by users of one department. Several values of one choice count bookings with any of them; filters of different choices all have to match.

Period, scope, breakdown and filters are part of the page address. Bookmark or share it to open the same view again.

## Export

**Export CSV** downloads the counted bookings of the current view, one row per booking, with resource, group, times, hours, price, payment status and the values of the choices. It contains no names, email addresses or notes; free-text user attributes appear only if the operator enabled them for statistics. Spreadsheet programs open the file directly.

## Rules

[Usage statistics spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-usage-statistics/specs/usage-statistics/spec.md), [statistics page spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-usage-statistics/specs/usage-statistics-ui/spec.md).
