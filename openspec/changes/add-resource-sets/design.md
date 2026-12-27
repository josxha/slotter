# Design

## Context

`Resource.Instances` is a count read by the booking conflict check, events, blocks, the calendar layout and statistics. Blocks block "all" or a number of instances of each of their resources. Bookings never reference an instance. The unmerged change `add-instance-names` (PR 217) added names per instance; Joscha chose separate device resources instead so that devices get their own page, blocks and maintenance log (#126).

## Goals / Non-Goals

Goals:
- Sets of device resources; bookings stay on the set.
- Blocks of single devices count against their set.
- No device in the calendar, booking page or event "uses".

Non-goals:
- Bookable or non-bookable flag for resources outside a set (#137).
- Maintenance log (#126).
- Assigning bookings or event bookings to devices.
- Data migration of existing instance counts.

## Decisions

### Kind and set reference on `Resource`
`Resource.Kind` (`Single`, `Set`, `Device`) and `Resource.SetId` (self reference, restrict on delete, set only for devices). A device keeps `GroupId` equal to its set's group; `ResourceService` writes it when the device or the set is saved. Devices have no overrides, options, booking fields, access roles or role schedules; the service clears or rejects them.
- Alternative: separate `ResourceSet` entity. Rejected: a set needs every setting a bookable resource has; duplicating them doubles forms, services and rules.
- Alternative: flag `IsSet` plus `SetId`. Rejected: three states read clearer than two flags.

### `Instances` stays as a stored count
`Resources.Instances` is kept and maintained by `ResourceService` inside the `WriteLock` transaction: number of devices for a set, 1 otherwise. The form no longer edits it. Existing queries (booking check, calendar, events, statistics) keep reading it.
- Alternative: count devices on every read. Rejected: many queries and projections read `Instances`; joining devices everywhere adds risk without behavior change.

### Blocked instances of a set
`BlockedTimeQueries.Intervals(set)` loads the blocks of the set and the blocks of its devices. Blocks of the set give n intervals as today. Each blocked device gives one interval per uncovered period; a device in overlapping blocks counts once (merged per device). The calendar places these intervals as blocked entries on the set's rows without the device name; the booking check, conflict list and event availability use the same intervals.

### Not bookable
`BookingRules` gets a violation `NotBookable` for devices. Booking, calendar and statistics resource lists filter `Kind != Device`; the block form lists devices below their set. `EventService` rejects devices as used resources and allows them as blocked resources.

### Migration and backups
One migration adds `Kind` and `SetId` and sets `Instances = 1` for all resources (no data migration, agreed with Joscha). Backup format +1; the upgrade from the previous format sets `Instances` to 1 and `Kind` to `Single`. If another open change also raises the format, the second to merge renumbers. Resetting all migrations is allowed but not needed.

## Risks / Trade-offs

- Existing resources with several instances lose their capacity on upgrade → operators recreate sets with devices; stated in the release notes and the decision log.
- `Instances` can drift if a device is changed outside `ResourceService` → all device changes go through it; a test checks the count after move, delete and kind change.
