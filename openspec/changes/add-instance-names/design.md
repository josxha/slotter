# Design

## Context

`Resource.Instances` is a count read by the booking conflict check, events, the calendar layout and statistics. `BlockedTime.Instances` is a number per resource (null = all), shared by all resources of the block (`BlockedTimeResource`). Bookings never reference an instance and keep doing so (see proposal).

## Goals / Non-Goals

**Goals:**
- Stable instance identity, so blocks (and later maintenance entries) follow renames.
- Booking conflict check stays a count.

**Non-Goals:**
- Assigning bookings or event bookings to instances.
- Selected instances in event blocks.

## Decisions

### Instance rows, count kept
New entity `ResourceInstance` (`Id`, `ResourceId`, `Name`, `NormalizedName`, `Position`), unique index (`ResourceId`, `NormalizedName`), cascade delete with the resource. `Resource.Instances` stays the count; `ResourceService` writes rows only when the count is above one and keeps count and rows equal in the same transaction.
- Alternative: derive the count from rows. Rejected: booking, block, event, calendar and statistics code reads `Instances`; changing all of it adds risk without behavior change.
- Alternative: names as a list column. Rejected: blocks need a reference that survives renames.

### Selected instances in blocks
New `BlockedTimeInstance` (`BlockedTimeId`, `InstanceId` nullable FK set null, `ResourceId`, `InstanceName`). A block has a mode: `Instances == null && no rows` = all, `Instances = n` = number, rows present = selected. `InstanceName` is written on save and on rename; it keeps the name when an ended block loses its instance. `ResourceService` rejects removing an instance referenced by a block whose end is null or in the future.
- Alternative: one instance number per resource on `BlockedTimeResource`. Rejected: does not name instances.

### Counting blocked instances
`BlockedTimeQueries` returns, per resource and moment, the distinct selected instance ids plus the sum of numbers, capped at `Instances`. The booking conflict check and the calendar keep using the resulting count. Selected entries carry the instance name to `CalendarLayout`, which places them like other blocked entries and labels them.

### Forms
`ResourceFormModel` holds the instance list. Raising the count appends the next free numbers (skipping used names); lowering removes from the end; each row has a remove button. `BlockFormModel` gets a third instance mode "selected" with one multi-select of instance names per selected resource with several instances.

### Event log
Block events list selected instances in their details ("Prusa MK4: 1, 3"). Resource change events include instance name changes.

### Migration and backups
Migration creates both tables and inserts names "1".."n" for resources with `Instances > 1`. Backup format raised by one with sections `ResourceInstances` and `BlockedTimeInstances`; the upgrade from the previous version generates names the same way. Version and decision numbers are taken from `main` at apply time.

## Risks / Trade-offs

- [Count and rows drift apart] → only `ResourceService` writes both; tests check the invariant for create, edit, copy and restore.
- [Parallel PRs raise backup format and decision numbers] → renumber when merging `main`.

## Migration Plan

Automatic migration at start. Rollback needs a database restore.
