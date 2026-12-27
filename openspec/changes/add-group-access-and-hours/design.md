# Design

## Context

`Resource` stores `BookableByAll`, access roles (`ResourceRole` with `ResourceRoleKind.Access`), a required `DefaultScheduleId` and `ResourceRoleSchedule` rows. `BookingRules` reads them directly; `BookingCalendarService`, `OpeningHoursService` (schedule deletion), role deletion and the resource list do the same. `ResourceGroup` only has name, description and booking fields.

## Goals / Non-Goals

**Goals:**
- One place that resolves the effective access and schedules of a resource; all readers use it.
- No behavior change for existing data.

**Non-Goals:**
- Group-level end rule, cancellation deadline, buffers, slot length or prices.
- Group-level maximum booking lead time (separate issue).

## Decisions

### Sources stored on the resource
`Resource` gets `AccessSource` (`Own`, `Group`, `GroupAndOwn`) and `HoursSource` (`Own`, `Group`). `DefaultScheduleId` becomes nullable; it is required when `HoursSource = Own`. With `Group`, own access roles, `BookableByAll`, own default schedule and own role schedules are cleared on save, so no stale values remain.
Alternative: nullable own fields meaning "inherit". Rejected: it cannot express "group plus own roles" and makes "not set" ambiguous.

### Group settings
`ResourceGroup` gets `AccessMode` (`None`, `All`, `Roles`), `ResourceGroupRole` (group id, role id) and nullable `DefaultScheduleId` with `ResourceGroupRoleSchedule` rows. No opening hours = `DefaultScheduleId` null and no role schedules.

### Effective settings resolver
A pure domain type `EffectiveResourceSettings` (in `Slotter/Bookables`, no EF Core) takes a resource with its group loaded and returns: bookable by all, access role ids, default schedule id, role schedules, and for access and hours whether they come from the group. `BookingRules`, `BookingCalendarService`, the resource list and `ResourceText` use it. `GroupAndOwn` with group access `All` resolves to all.
Queries that load resources for rules include the group with its roles and role schedules.

### Validation
`ResourceRules` validates the source against the group: source `Group`/`GroupAndOwn` needs a group with that setting; `GroupAndOwn` needs at least one own role. `ResourceGroupService` rejects removing a setting while resources use it (one transaction with the save) and validates duplicate role schedules like resources.

### Usage checks
Schedule deletion and role deletion also check group rows and name the groups.

### Copy
`Resource.CopyAsNew` copies both sources.

### Backups
Groups and resources carry the new fields; the backup format version increases by one with an upgrade step that sets missing sources to `Own` and group access to `None`.

## Risks / Trade-offs

- [Readers that bypass the resolver keep using own fields] → Make own schedule fields nullable so the compiler flags every use; search for `BookableByAll`, `RoleIds(ResourceRoleKind.Access)`, `RoleSchedules`.
- [Draft PR 190 changes the same forms] → The second PR to merge resolves conflicts; no shared model changes.

## Migration Plan

EF Core migration: new columns and tables; existing resources get `AccessSource = Own`, `HoursSource = Own`; existing groups get `AccessMode = None`. No data is moved. Rollback = restore a backup taken before the update (no downgrade).
