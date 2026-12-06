# Opening hours

Opening hours are named schedules (e.g. "Building", "Lab"). They define when something is open. Path: **Administration → Opening hours** (`/opening-hours`).

## Concepts

- **Weekly windows**: per weekday open or closed, with one or more time windows (e.g. 12:30–13:15 and 13:45–18:30).
- **Validity period**: optional start and end date. Outside of it the schedule is closed.
- **Exceptions**: a date or date range with a reason, either closed (e.g. a holiday) or with its own time windows. Several exceptions with own windows may cover the same date if their windows do not overlap, e.g. a morning event and an evening session; their windows add up.
- **Parent schedule**: limits a schedule. A child is only open when both the child and its parent are open, e.g. "Lab" inside "Building".
- Times are local wall-clock times in the instance time zone (see [Configuration](../get-started/configuration.md)).

## Create or edit a schedule

1. Open **Opening hours** and select **New schedule** or an existing schedule.
2. Enter the name, and optionally a parent and a validity period.
3. Per weekday, switch open or closed and enter the time windows. Use **Copy to** to apply one day's windows to other days.
4. Add exceptions with **Add exception**.
5. Save. Errors are shown at the affected field; nothing is saved while errors exist.

The week preview of a saved schedule shows the effective opening hours including exceptions and parent limits. Days changed by an exception show its reason.

## Delete a schedule

Delete asks for confirmation. A schedule that is still in use (e.g. as parent of another schedule) cannot be deleted; the page shows why.

## Rules

Exact rules (overlaps, validity, intersection with parent, cycles): [opening-hours spec](https://github.com/josxha/slotter/blob/main/openspec/specs/opening-hours/spec.md), [management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/opening-hours-management-ui/spec.md).
