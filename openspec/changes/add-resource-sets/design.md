# Design

## Context

`Resource.Instances` is a count read by the booking conflict check, events, blocks, the calendar layout and statistics. Blocks block "all" or a number of instances of each of their resources. Bookings never reference an instance. The unmerged change `add-instance-names` (PR 217) added names per instance; the proposal review chose separate member resources instead so that members get their own page, blocks and maintenance log (#126).

## Goals / Non-Goals

Goals:
- Sets of member resources; bookings stay on the set.
- Blocks of single members count against their set.
- No member in the calendar, booking page or event "uses".

Non-goals:
- Bookable or non-bookable flag for resources outside a set (#137).
- Maintenance log (#126).
- Assigning bookings or event bookings to members.
- Data migration of existing instance counts.

## Decisions

### Kind and set reference on `Resource`
`Resource.Kind` (`Single`, `Set`, `Member`) and `Resource.SetId` (self reference, restrict on delete, set only for members). A member keeps `GroupId` equal to its set's group; `ResourceService` writes it when the member or the set is saved. Members have no overrides, options, booking fields, access roles or role schedules; the service clears or rejects them.
- Alternative: separate `ResourceSet` entity. Rejected: a set needs every setting a bookable resource has; duplicating them doubles forms, services and rules.
- Alternative: flag `IsSet` plus `SetId`. Rejected: three states read clearer than two flags.

### `Instances` stays as a stored count
`Resources.Instances` is kept and maintained by `ResourceService` inside the `WriteLock` transaction: number of members for a set, 1 otherwise. The form no longer edits it. Existing queries (booking check, calendar, events, statistics) keep reading it.
- Alternative: count members on every read. Rejected: many queries and projections read `Instances`; joining members everywhere adds risk without behavior change.

### Blocked instances of a set
`BlockedTimeQueries.Intervals(set)` loads the blocks of the set and the blocks of its members. Blocks of the set give n intervals as today. Each blocked member gives one interval per uncovered period; a member in overlapping blocks counts once (merged per member). The calendar places these intervals as blocked entries on the set's rows without the member name; the booking check, conflict list and event availability use the same intervals.

### Blocked instances per resource
`BlockedTimeResource.Instances` (null = all) replaces `BlockedTime.Instances`, so one block can take 1 of one set and all of another, as event resources already do. The form shows a choice only for sets with more than one member: all members, a number, or selected members, which are saved as member rows instead of the set row. The migration of this change copies the block's value to its rows; the backup upgrade to format 17 moves it from each `BlockedTimes` row to its `BlockedTimeResources` rows (the upgrade keeps the values of the blocks read so far; the catalog reads `BlockedTimes` first).

### Not bookable
One shared query (`Resources.Bookable()`) excludes members and sets without members; the booking page and the calendar with its filters read it. Its rule `Resource.CanBeBooked` serves `Resource.IsBookable` and `ResourceSummary.IsBookable` (event "uses" selection). Statistics exclude only members, so a set without members keeps the statistics of its past bookings. `BookingRules` gets a violation `NotBookable` for members as a safety net, so a list that misses the filter still cannot book a member. The block form lists members below their set. `EventService` and `EventTemplateService` reject members as used resources and allow them as blocked resources. #137 can reuse the query and the rule for resources outside a set.

### Why members are resources
- Alternative: a separate member record (name, description, set). Rejected: blocks, the event log, deletion, backups and the coming maintenance log (#126) would need a second target type; a member leaving its set would have to be recreated. Cost of the chosen way: unused booking columns on members, kept empty by `ResourceService`.

### Migration and backups
One migration adds `Kind` and `SetId` and sets `Instances = 1` for all resources (no data migration, agreed in the proposal review). Backup format +1; the upgrade from the previous format sets `Instances` to 1 and `Kind` to `Single`. Resetting all migrations is allowed but not needed.

## Risks / Trade-offs

- Existing resources with several instances lose their capacity on upgrade → operators recreate sets with members; stated in the release notes and the decision log.
- `Instances` can drift if a member is changed outside `ResourceService` → all member changes go through it; a test checks the count after move, delete and kind change.
