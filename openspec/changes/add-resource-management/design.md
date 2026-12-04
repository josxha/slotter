# Design

## Context

- Opening hours (`Slotter/OpeningHours`): named schedules, `OpeningHoursCalculator.GetDay` and `IsWithinOpeningHours` (interval inside one schedule). Rules are free of EF and UI.
- Access control (`Slotter/Authorization`): permission catalog, Identity roles assigned to users, `PermissionHandler` reads the database on each check (5 s scope cache), built-in role `Administrator`. Decision 014 deferred groups to this use case.
- Pages follow the opening hours and role pages: list page, form page, MudBlazor dialogs, `IDbContextFactory`, resx strings, `AdminNavGroup` entries.
- No bookings exist yet. The booking rule check is a domain API without a caller in this change.

## Goals / Non-Goals

**Goals:**
- Resource data with EF Core persistence and one migration.
- Pure, unit-tested rules for validation, access, booking for others, applicable schedules, end rule, price and the booking rule check.

**Non-Goals:**
- Booking UI, availability per instance, conflict checks with other bookings.
- User groups as a separate concept.

## Decisions

### D1 Roles grant booking access (no user groups)
Resources reference Identity roles (`AspNetRoles.Id`). A role can hold management permissions, booking access to resources, or both (e.g. "Laser" only for booking, "Student assistant" with the permissions "manage opening hours" and "book for others").
- Why: one assignment concept for operators. Role members are already managed on the role pages with search and confirmation.
- Alternative: separate user groups (first draft). Rejected: two parallel membership concepts.
- Consequence: `ManageRoles` holders decide who may book restricted resources. A permission that only manages members of selected roles is out of scope.

### D2 Resource model
- `Resource`: Id, Name, NormalizedName (unique), Description, PricePerHour (`decimal(9,2)`), Instances, SlotMinutes, MinDurationMinutes (nullable), DefaultScheduleId (FK, restrict), EndRule (enum as string), BookableByAll, SelfBookingEveryone (bool, default false), MaterialRequired.
- `ResourceMaterial`: Id, ResourceId (cascade), Name, NormalizedName, PricePerHour, PriceMode (enum as string `Adds`/`Replaces`); unique (ResourceId, NormalizedName).
- `ResourceRole`: (ResourceId cascade, RoleId restrict, Kind `Access`/`SelfBooking`), key (ResourceId, RoleId, Kind). `SelfBooking` roles are only used when `SelfBookingEveryone` is false; no subset check, access is checked separately.
- `ResourceRoleSchedule`: (ResourceId cascade, RoleId restrict, ScheduleId restrict), key (ResourceId, RoleId).
- Restrict on role and schedule FKs backs the "in use" rules in the database as well as in the services.

### D3 Rules as pure functions
`Slotter/Bookables/ResourceRules` (folder `Bookables`, because `Slotter/Resources` holds the resx files) (validation), `BookingRules.Check(request)` returning violation codes, `PriceCalculator.PerHour(resource, material)`. The request carries the resource, whether the booking user holds "book for others", the role ids of the user the booking is for and whether that user is `Administrator`, the applicable schedules, interval and material.
- Access (may be booked for): `BookableByAll` or `Administrator` or an `Access` role of the resource among the target user's roles.
- Self-booking (booking user = target user): access and (`Administrator` or `SelfBookingEveryone` or a `SelfBooking` role among the user's roles). Default: nobody Use case: bookings are prepaid without a payment system, so staff book for users.
- Booking for others (booking user ≠ target user): the booking user holds permission `BookForOthers`, read through `PermissionStore` on each check (no 5 s cache, so changes apply immediately) Assigned once per role, not per resource. Booking access is checked for the target user only.
- Applicable schedules: default + role schedules of the target user's roles.
- End rules per schedule, using `OpeningHoursCalculator.GetDay`:
  - `WithinOpeningHours`: existing `IsWithinOpeningHours`.
  - `EndMayExceed`: the start minute lies in an open window of its day (`start <= t < end`).
  - `EndInLaterOpening`: start as above; the end lies in an open window of its day (`window.Start < end <= window.End`).
- An interval fits if one schedule satisfies the rule (no union of windows across schedules).
- Slot boundaries: minutes since local midnight of start and end are multiples of `SlotMinutes`. Times are wall-clock times of `OpeningHours:TimeZone` (decision 011).

### D4 Services
`ResourceService` (scoped, `IDbContextFactory`): list, get, save (validation, uniqueness, replace child collections), delete, `CheckBookingAsync(bookingUserId, targetUserId, resourceId, start, end, materialId)` which loads role ids from `AspNetUserRoles` (no cache, changes apply immediately) and calls `BookingRules`.

### D4a Events
Create, change and delete of a resource are recorded through `IEventRecorder` after success, with types in `EventLog/EventTypes.cs` and resx templates `Event_Resource_<Type>` (en, de).

### D5 Deletion of schedules and roles
`OpeningHoursService.DeleteAsync` also checks `Resources.DefaultScheduleId` and `ResourceRoleSchedules.ScheduleId`; `RoleService.DeleteAsync` checks `ResourceRoles` and `ResourceRoleSchedules`. Both report resource names (codes `ScheduleUsedByResource`, `RoleUsedByResource`). Check and delete run in one transaction; FK restrict catches a reference added in between.

### D6 Permission and navigation
`Permissions.ManageResources` and `Permissions.BookForOthers` added to `All` with resx keys. `BookForOthers` guards no page; the booking use case uses it. Pages `/resources`, `/resources/new`, `/resources/{id}`; entry in `AdminNavGroup`. Role selections in the form list all roles including `Administrator` (selecting it has no extra effect).

### D7 Prices
Amounts are stored without currency. One currency per instance: `App:Currency` (ISO 4217 code, default `EUR`) in `appsettings.json` or an override; unknown codes fail on start. Display: `CurrencyFormat` uses the currency's symbol with the UI culture's number format (`C2`). No conversion; changing the setting relabels stored amounts.

### D8 Concurrency
Last write wins as in decision 013.

## Risks / Trade-offs

- [Rule check has no caller yet] → unit tests cover every violation; the booking use case calls `CheckBookingAsync`.
- [`ManageRoles` holders control booking access and can grant themselves any permission] → accepted (decision 014 already notes the escalation); a member-only permission can follow.
- [Many small booking roles clutter the role list] → acceptable for installations with about ten machines.
- [Materials unlocked per role by introductions not modelled] → later use case "manage events".

## Migration Plan

One migration `AddResources`. No data migration. Rollback: revert the migration.
