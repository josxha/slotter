# Proposal

## Why

Slotter has no opening hours, so resources and bookings cannot be checked against availability. The legacy system (Booked Scheduler) had no day overrides on top of weekly hours, no dependency between schedules, and did not enforce the lab's own hours.

## What Changes

- Named **opening hours schedules**, e.g. "Building" and "Lab".
- Per weekday zero or more non-overlapping **time windows**. A weekday without windows is closed.
- Optional **validity period**. Outside it the schedule is closed.
- **Date exceptions** for a date or date range: closed or own windows, replacing the weekly windows. Each has a reason.
- Optional **parent schedule**. Effective hours = own hours ∩ parent's effective hours. Cycles are rejected.
- **Effective hours query**: open windows of a date; check whether an interval lies within opening hours.
- **Delete only when unused** (not a parent of another schedule).
- **Management UI** in English and German: list, create, edit, delete, exceptions, week preview.
- **Access control**: permission "manage opening hours", granted for now through an `Administrator` role assigned via configuration.
- Out of scope: resources, bookings, slot length, resource blackouts, announcements, REST API.

## Capabilities

### New Capabilities
- `opening-hours`: Schedules, weekly windows, validity, exceptions, parent limits, effective-hours calculation, create/change/delete rules.
- `opening-hours-management-ui`: Management pages and access control.

### Modified Capabilities
<!-- None: no specs exist yet. -->

## Impact

- EF Core entities and migration in `Slotter/Data`; domain and service code in `Slotter/OpeningHours`.
- Blazor pages in `Slotter/Components/Pages/OpeningHours`, nav entry, resx strings (en, de).
- Identity role support, authorization policy, configuration section for initial administrators (replaced by role management later).
- New test project `Slotter.Tests` (xUnit).
- New entries in `docs/decisions.md`.
