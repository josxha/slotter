# Proposal

## Why

Slotter has no notion of when the lab or the building is open, so nothing can be booked against real availability yet. In the legacy system (Booked Scheduler) opening hours were approximated by "schedules" made of a gap-free 24-hour slot grid: the lab's own hours were only highlighted in a template patch and never enforced, there was no way to override a single day (holidays, shortened days) on top of a weekly grid, and one schedule could not be limited by another (lab hours inside building hours). Opening hours are a prerequisite for resources and bookings, so they come first.

## What Changes

- New domain concept **opening hours schedule**: a named set of weekly opening hours, e.g. "Building" and "Lab".
- Per weekday, zero or more non-overlapping **time windows** (e.g. Mon 12:30–13:15 and 13:45–18:30). A weekday without windows is closed. Replaces the legacy "slot grid covering 00:00–24:00 with blocked slots".
- Optional **validity period** (start date and/or end date). Outside it the schedule is closed.
- **Date exceptions** for a single day or a date range: either closed (holiday) or open with their own time windows, replacing the weekly hours on those dates. Each exception has a reason shown to users.
- Optional **parent schedule**: a schedule can be limited by another one. Its effective opening hours are the intersection with the parent's effective opening hours (e.g. lab hours never extend beyond building hours, and a building holiday closes the lab too). Cycles are rejected.
- **Effective opening hours query**: one domain service answers "which windows are open on date D" and "is the interval [start, end) fully inside opening hours" for later use by bookings.
- **Deletion only when unused**: a schedule that is the parent of another schedule cannot be deleted. (Resources do not exist yet; the rule is extended when they are added.)
- **Management UI** (English and German) to list, create, edit and delete schedules, edit weekly windows and exceptions, and preview the effective opening hours of a week.
- **Access control**: only users with the new permission "manage opening hours" can open the management pages. Until role management (separate use case) exists, the permission is granted through an `Administrator` role assigned via configuration.
- Not in scope: resources, bookings, slot length (belongs to resources), blackout periods for resources, notifications/announcements about changed hours, REST API.

## Capabilities

### New Capabilities
- `opening-hours`: Named opening hours schedules with weekly time windows, validity period, date exceptions, parent limits, the effective-hours calculation and the rules for creating, changing and deleting schedules.
- `opening-hours-management-ui`: The pages and access control through which authorized staff manage opening hours schedules.

### Modified Capabilities
<!-- None: no specs exist yet. -->

## Impact

- New EF Core entities and a migration (SQLite) in `Slotter/Data`; new domain/service code under `Slotter/OpeningHours`.
- New Blazor pages under `Slotter/Components/Pages/OpeningHours`, nav menu entry, resx strings in `AppStrings.resx` and `AppStrings.de.resx`.
- Identity gets role support (`AddRoles<IdentityRole>()`), an authorization policy and a configuration section for initial administrators. The role management use case will later replace the configuration-based assignment.
- New test project `Slotter.Tests` (xUnit) for the domain rules.
- New entry in `docs/decisions.md` for the opening hours model.
