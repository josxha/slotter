# Design

## Context

- Opening hours (`Slotter/OpeningHours`): named schedules, `OpeningHoursCalculator.GetDay` and `IsWithinOpeningHours` (interval inside one schedule). Rules are free of EF and UI.
- Access control (`Slotter/Authorization`): permission catalog, roles assigned to users, `PermissionHandler` reads the database on each check (5 s scope cache). Decision 014 deferred groups to this use case.
- Pages follow the opening hours and role pages: list page, form page, MudBlazor dialogs, `IDbContextFactory`, resx strings, `AdminNavGroup` entries.
- No bookings exist yet. The booking rule check is a domain API without a caller in this change.

## Goals / Non-Goals

**Goals:**
- Resource and group data with EF Core persistence and one migration.
- Pure, unit-tested rules for validation, access, applicable schedules, end rule, price and the booking rule check.

**Non-Goals:**
- Booking UI, availability per instance, conflict checks with other bookings.
- Group-based roles or permissions.

## Decisions

### D1 Groups are separate from Identity roles
Own tables `UserGroups` (Id, Name, NormalizedName unique, Description) and `UserGroupMembers` (GroupId, UserId; composite key; cascade on group and user delete).
- Why: roles grant management permissions, groups grant booking access. Mixing them would let a booking group grant admin functions and would change `PermissionHandler`.
- Alternative: Identity roles with a "kind" flag. Rejected: role pages, Administrator rules and claims would need filtering everywhere.

### D2 Resource model
- `Resource`: Id, Name, NormalizedName (unique), Description, PricePerHour (`decimal(9,2)`), Instances, SlotMinutes, MinDurationMinutes (nullable), DefaultScheduleId (FK, restrict), EndRule (enum stored as string), BookableByAll, MaterialRequired.
- `ResourceMaterial`: Id, ResourceId (cascade), Name, PricePerHour, PriceMode (enum as string `Adds`/`Replaces`); unique (ResourceId, normalized name).
- `ResourceAccessGroup`: (ResourceId cascade, GroupId restrict).
- `ResourceGroupSchedule`: (ResourceId cascade, GroupId restrict, ScheduleId restrict), key (ResourceId, GroupId).
- Restrict on group and schedule FKs backs the "delete only unused" rules in the database as well as in the services.
- SQLite stores `decimal` as TEXT; sorting and comparison by price are not needed in queries.

### D3 Rules as pure functions
`Slotter/Resources/ResourceRules` (validation of a resource input), `BookingRules.Check(resource, userGroupIds, schedules, start, end, materialId)` returning a list of violation codes, `PriceCalculator.PerHour(resource, material)`.
- Applicable schedules: default + group schedules whose group is in `userGroupIds`.
- End rules per schedule, using `OpeningHoursCalculator.GetDay`:
  - `WithinOpeningHours`: existing `IsWithinOpeningHours`.
  - `EndMayExceed`: the start minute lies in an open window of its day (`start <= t < end` of a window).
  - `EndInLaterOpening`: start as above; the end lies in an open window of its day (`window.Start < end <= window.End`, end exclusive).
- An interval fits if one schedule satisfies the rule (no union of windows across schedules).
- Slot boundaries: minutes since local midnight of start and end are multiples of `SlotMinutes`. Times are wall-clock times of `OpeningHours:TimeZone` (decision 011).

### D4 Services
`ResourceService` and `GroupService` (scoped, `IDbContextFactory`): list, get, save (validation via rules, uniqueness check, replace child collections), delete (in-use check and delete in one transaction), member search/add/remove. Member search reuses the query of `RoleService.SearchUsersAsync` (move to a shared `UserSearch` helper). `ResourceService.CheckBookingAsync(userId, resourceId, start, end, materialId)` loads data and calls `BookingRules`.

### D5 Schedule deletion
`OpeningHoursService.DeleteAsync` also checks `Resources.DefaultScheduleId` and `ResourceGroupSchedules.ScheduleId` and reports resource names with code `ScheduleUsedByResource`.

### D6 Permissions and navigation
`Permissions.ManageResources`, `Permissions.ManageGroups` added to `All` with resx keys. Pages `/resources`, `/resources/new`, `/resources/{id}`, `/groups`, `/groups/new`, `/groups/{id}`; entries in `AdminNavGroup`.

### D7 Prices
Amounts are stored without currency and shown with the UI culture's currency format (`C2`). The installation runs in Germany; a currency setting can be added when needed.

### D8 Concurrency
Last write wins as in decision 013. Deleting a group or schedule checks usage and deletes in one transaction; FK restrict catches a reference added in between and is reported as "in use".

## Risks / Trade-offs

- [Rule check has no caller yet] → unit tests cover every violation; the booking use case calls `CheckBookingAsync`.
- [`ManageGroups` holders can give anyone access to every restricted resource] → accepted; same trust level as HiWis in the legacy system. Delegated administration per group can be added later.
- [Group membership changes affect access immediately, but a booking check result is not cached] → no cache needed; one query per check.
- [Material per group (unlocked by introductions) not modelled] → later use case "manage events" can add it.

## Migration Plan

One migration `AddResourcesAndGroups`. No data migration. Rollback: revert the migration.
