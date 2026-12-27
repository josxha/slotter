# Design

## Context

`Resource` stores price, unit, slot length, minimum duration, buffers, end rule, cancellation deadline, `BookableByAll`, access roles (`ResourceRole` with a `Kind` that has only `Access`), a required default schedule and role schedules. `ResourceGroup` has name, description and booking fields; `GroupId` on the resource is optional. `ResourceOptionValue` overrides price and booking rules with nullable fields (null = not overridden). Readers use the resource fields directly.

## Goals / Non-Goals

**Goals:**
- One resolver for the settings that apply to a resource; every reader uses it.
- Same shape for group defaults and resource overrides, so validation and form code are shared.
- Existing data keeps its behavior after the migration.

**Non-Goals:**
- Options assigned on the group level (possible follow-up).
- Group-level maximum booking lead time (separate issue, builds on this).

## Decisions

### Shared settings type
An EF Core owned type `BookingSettings` (price, price unit, slot minutes, minimum duration, end rule, cancellation deadline, buffer before/after, bookable by all, default schedule id) is used by `ResourceGroup` (all values required where the spec requires them) and by `Resource` (values only meaningful when overridden).
Alternative: nullable columns on the resource meaning "inherit", as on option values. Rejected: minimum duration and cancellation deadline already use null as a value ("one slot", "cannot cancel").

### Override flags
`Resource.Overrides` is a flags enum (`Price`, `SlotLength`, `MinDuration`, `EndRule`, `CancellationDeadline`, `Buffers`, `Access`, `OpeningHours`). Saving clears the values of settings that are not overridden, so no stale values remain.

### Roles and role schedules
`ResourceGroupAccessRole` and `ResourceGroupRoleSchedule` mirror the resource tables. `ResourceRole.Kind` and `ResourceRoleKind` are removed (one value only). Resource access roles and role schedules exist only with the matching override.

### Resolver
`ResourceSettings.For(resource)` (pure, in `Slotter/Bookables`) needs the resource with its group, group roles and group role schedules loaded, and returns the values that apply plus which are overridden. `BookingRules`, `BookingCalendarService`, events, statistics, list and form use it. Queries that need rules include the group graph.

### Validation
One validator for `BookingSettings` (slot length, minimum duration, buffers on the slot grid, deadline range, price, roles when restricted, duplicate role schedules) runs for groups and for resource overrides. Resource-specific checks (options with booking rules, value slot length a multiple of the resource slot length) use the resolved slot length; saving a group re-checks its resources without slot length override.

### Forms
The resource form uses the switch pattern of the option form ("Overrides …"). The group form reuses the same settings components with inputs always shown.

### Migration
1. Create a group "Other" (suffix " (2)", … if the name exists) for resources without group, only if such resources exist.
2. For each group and each setting, the group default is the value most resources of the group use (ties: first resource by name). Opening hours compare default schedule and role schedules as a whole; access compares "all" or the role set as a whole.
3. Resources with another value get the override flag; their values stay.
4. Groups without resources get the standard defaults and the first schedule by name; if no schedule exists, a schedule "Default" without windows is created.
Data steps run as SQL in the migration after the schema steps. Backup format version +1 with an upgrade step that applies the same rules in C#; both are tested with the same fixtures.

## Risks / Trade-offs

- [Readers keep using raw resource fields] → Resource fields move into the owned type and are only read through the resolver; search for the old property names.
- [Migration picks a default that differs from what staff expect] → Behavior is unchanged; staff can change group defaults and drop overrides afterwards.
- [Large diff touching the same forms as draft PR 190] → The PR merged second resolves conflicts.

## Migration Plan

Deploy with the migration; take a backup before (no downgrade). Rollback = restore the backup on the previous version.
