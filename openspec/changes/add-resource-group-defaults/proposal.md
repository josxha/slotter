# Proposal

## Why

Resources in a group usually share their booking settings, but every setting can only be set per resource, so similar resources have to be configured and kept in sync by hand. Option values already override resource settings; groups do not take part.

## What Changes

- **BREAKING** Every resource belongs to exactly one group.
- A group holds the booking defaults of its resources: price with unit, slot length, minimum duration, end rule, cancellation deadline, buffers, booking access (all signed-in users by default, or selected roles) and opening hours (default schedule required, plus role schedules).
- A resource uses the group's values and can override each of them, like an option value overrides the resource: group → resource → option value. An override replaces the group's value; nothing is merged.
- Changing a group default applies to every resource of the group without that override.
- Resource form: switches "Overrides …" per setting, off by default; while off the group's value is shown. Group form: all defaults.
- Resource list marks overridden values. "No group" disappears from the resource list, calendar and statistics.
- Schedules and roles used by a group cannot be deleted.
- Migration keeps the behavior of existing resources (see design.md).
- Booking fields stay additive (group fields, then resource fields).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resource-groups`: group required for every resource; group booking defaults, group booking access, group opening hours.
- `resources`: settings come from the group unless overridden; resource data, default schedule, role schedules, booking access, end rule, cancellation deadline and buffers reworded accordingly.
- `resource-management-ui`: resource list marks overrides and drops "without group"; resource form with overrides; group form with defaults; price field in both forms.
- `opening-hours`: a schedule used by a group cannot be deleted.
- `access-control`: a role used by a group cannot be deleted.
- `booking-calendar`, `usage-statistics`, `usage-statistics-ui`: no "no group" ordering or sum.

## Impact

- Data model: group gets the booking settings, access roles and role schedules; resource gets override flags; `ResourceRole.Kind` is removed. EF Core migration with data migration.
- Rules and services that read resource settings resolve them through one resolver (`BookingRules`, `ResourceRules`, `ResourceService`, `ResourceGroupService`, `BookingCalendarService`, `OpeningHoursService`, role deletion, events using resources, usage statistics).
- Pages: resource form, resource list, group form, group list.
- Backup format version and upgrade step.
- Docs: resources and resource groups feature pages.
- Draft PR 190 (content translations) changes the same forms; the PR merged second resolves the conflicts.
