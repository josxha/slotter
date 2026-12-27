# Design

## Context

`Resource.Instances` is a count; bookings, blocks and events reference a resource and a number of instances, never a specific instance. The calendar places bookings on rows that do not represent instances. Instance names must not change any of this.

## Goals / Non-Goals

**Goals:**
- Stable identity for instances, so log entries follow renames.
- Maintenance log as its own domain folder, testable without UI.

**Non-Goals:**
- Assigning bookings, blocks or events to instances.
- Intervals, reminders, attachments, out-of-order status.

## Decisions

### Instances as rows, count kept
New entity `ResourceInstance` (`Id`, `ResourceId`, `Name`, `NormalizedName`, `Position`), unique index on (`ResourceId`, `NormalizedName`). `Resource.Instances` stays the count used by booking rules; `ResourceService` keeps it equal to the number of instance rows when the resource has more than one instance and stores no rows for one instance.
- Alternative: derive the count from the rows. Rejected: every booking, block, event and calendar query reads `Instances`; changing them all adds risk without behavior change.
- Alternative: names as a JSON list on the resource. Rejected: entries need a stable reference that survives renames.

### Entries keep the instance name
`MaintenanceEntry` has `ResourceId` (cascade delete), `InstanceId` (nullable, set null on delete) and `InstanceName` (text). Saving an entry and renaming an instance update `InstanceName`; removing an instance sets `InstanceId` to null and keeps `InstanceName`. The page shows `InstanceName`.
- Alternative: block removing instances with entries. Rejected: retired devices keep their history.

### Author
`AuthorId` (nullable FK, set null) plus `AuthorName` written at save. `IUserDeletionParticipant` replaces `AuthorName` with "deleted user" for both deletion modes, because the entry documents the device, not the person.

### Domain and service
`Slotter/Maintenance`: `MaintenanceEntry`, `MaintenanceTypes` enum, `MaintenanceRules` (validation, last entry per resource and instance, pure), `MaintenanceService` (checks "Maintain resources", writes in one transaction under `WriteLock`, records events after success). Event types `MaintenanceEntryCreated/Changed/Deleted`.

### Pages
`Components/Pages/Maintenance/Index.razor` (`/maintenance`) and `Log.razor` (`/maintenance/{resourceId:int}`), entry form as dialog. Nav entry among daily entries after "Blocks".

### Resource form
Instance names edited in `ResourceFormModel` as a list; the numeric field stays. Raising the count appends the next free numbers ("1", "2", … skipping used names); lowering removes from the end; each row has a remove button.

### Backups and migration
Migration `InstanceNamesAndMaintenance` creates both tables and inserts names "1".."n" for resources with `Instances > 1`. Backup format raised by one with new sections `ResourceInstances` and `MaintenanceEntries`; the upgrade from the previous version generates instance names the same way. Decision log entry for instance rows and the kept count. Version and decision numbers are taken at apply time from `main` (open PRs also raise them).

## Risks / Trade-offs

- [Count and rows drift apart] → only `ResourceService` writes both, in one transaction; a unit test checks the invariant after each save path (create, edit, copy, restore).
- [Parallel PRs raise the backup format] → rebase before merge and renumber.

## Migration Plan

Automatic migration at start. Rollback needs a database restore, as for every migration.
