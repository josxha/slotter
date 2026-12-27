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
An EF Core owned type `BookingSettings` (price, price unit, slot minutes, minimum duration, end rule, cancellation deadline, buffer before/after, bookable by all) is used by `ResourceGroup.Defaults` and `Resource.Own` (values only meaningful when overridden). Its columns keep the existing names. The default schedule stays a separate foreign key column on both tables (`ResourceGroup.DefaultScheduleId`, `Resource.OwnDefaultScheduleId` mapped to the old column `DefaultScheduleId`).
Alternative: nullable columns on the resource meaning "inherit", as on option values. Rejected: minimum duration and cancellation deadline already use null as a value ("one slot", "cannot cancel").

### Override flags
`Resource.Overrides` is a flags enum (`Price`, `SlotLength`, `MinDuration`, `EndRule`, `CancellationDeadline`, `Buffers`, `Access`, `OpeningHours`). Saving clears the values of settings that are not overridden, so no stale values remain.

### Roles and role schedules
`ResourceGroupRole` and `ResourceGroupRoleSchedule` mirror the resource tables. `ResourceRole.Kind` and `ResourceRoleKind` are removed (one value only). Resource access roles and role schedules exist only with the matching override.

### Resolver
Unmapped properties on `Resource` (`Price`, `SlotMinutes`, `BookableByAll`, `DefaultScheduleId`, `AccessRoleIds`, `RoleSchedules`, …) return the own value when the setting is overridden and the group's value otherwise; setting one stores it as own value and sets the flag. Readers keep their code. The group with its access roles and role schedules and the resource's own roles and role schedules are auto-included in every resource query. EF Core loads collections in split queries by default (`DatabaseOptions`): one joined query over these collections multiplied the rows and took about a second per list.
Alternative: a separate `ResourceSettings.For(resource)` resolver called by every reader. Rejected: every reader would change and could forget the group.

### Validation
One validator for `BookingSettings` (slot length, minimum duration, buffers on the slot grid, deadline range, price, roles when restricted, duplicate role schedules) runs for groups and for resource overrides. Resource-specific checks (options with booking rules, value slot length a multiple of the resource slot length) use the resolved slot length; saving a group re-checks its resources without slot length override.

### Forms
The resource form uses the switch pattern of the option form ("Overrides …"). The group form reuses the same settings components with inputs always shown.

### Migration
1. Create a group "Other" (suffix " (2)", … if the name exists) for resources without group, only if such resources exist.
2. For each group and each setting, the group default is the value most resources of the group use (ties: first resource by name). Opening hours compare default schedule and role schedules as a whole; access compares "all" or the role set as a whole.
3. Resources with another value get the override flag; their values stay.
4. Groups without resources get the standard defaults and the first schedule by name; if no schedule exists, a schedule "Default" without windows is created.
The EF migration changes the schema and marks existing resources with `Overrides = -1`. `ResourceSettingsUpgrade` (C#) applies the steps above after the migrations and after every restore. The backup upgrade to format 12 marks resources the same way and leaves group rows without settings (a matching group keeps its own, a new one is upgraded), so restoring an older backup runs the same code. The database keeps `Resources.GroupId` and `ResourceGroups.DefaultScheduleId` nullable for these rows; validation requires both.

## Risks / Trade-offs

- [Readers keep using raw resource fields] → Resource fields move into the owned type and are only read through the resolver; search for the old property names.
- [Migration picks a default that differs from what staff expect] → Behavior is unchanged; staff can change group defaults and drop overrides afterwards.
- [Large diff touching the same forms as draft PR 190] → The PR merged second resolves conflicts.
- [A query projects a resolved property, so the group is not loaded] → `Resource.IsOwn` throws when a setting comes from a group that is not loaded; projections load the entity instead.
- [Global split queries change every query, and split queries outside a transaction can read rows from different moments] → Accepted: joins over the auto-included group collections made resource lists slow; writes run in transactions, lists tolerate a concurrent change.
- [`ResourceSettingsUpgrade` runs against the current model] → It has to keep working as `Resource` changes, for as long as format 9 backups can be restored; its tests cover that.
- [An older backup restored into a migrated database] → Format 9 group rows carry no settings, so a matching group keeps its settings and only new groups are upgraded.

## Migration Plan

Deploy with the migration; take a backup before. `Down` throws: there is no downgrade. Rollback = restore the backup on the previous version.
