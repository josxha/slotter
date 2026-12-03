# Proposal

## Why

Slotter has opening hours and roles but nothing to book. Resources (machines, rooms, introductions) and the rules who may book them are the base for every booking use case. In the legacy system (Booked Scheduler) booking rights come from user groups ("machine permission = member of the device group"), opening hours are fixed per resource, and material prices live outside the system in the wiki.

## What Changes

- **Resources** can be created, edited and deleted: name (unique), description, price per hour, number of parallel bookings (instances), slot length, minimum booking duration, opening hours schedule.
- **Opening hours per group**: a resource has a default schedule and optional other schedules for selected groups (e.g. OIL team may book during building hours).
- **End of a booking** relative to opening hours, per resource: within opening hours (default), end may exceed opening hours (3D printer), or end must fall into a later opening window (loan over the weekend).
- **Materials** per resource: name, price per hour, and whether the price adds to or replaces the resource price. Optional flag "material required"; otherwise "no material" is allowed.
- **Booking access** per resource: bookable by all signed-in users, or only by members of selected groups.
- **Groups** can be created, renamed and deleted; members are added and removed with confirmation before removal. Groups carry booking access and group schedules. Groups carry no roles.
- **Rule check** for later booking use cases: given a user and an interval, the system decides whether the user may book the resource and whether the interval fits slot length, minimum duration and opening hours.
- **Permissions** "manage resources" and "manage groups" in the permission catalog; pages in the administration navigation, visible per permission.
- **Deleting a schedule** is also rejected while a resource uses it.
- Out of scope: bookings and their deletion with the resource (no bookings exist yet), booking attributes such as cost bearer, materials unlocked per group by introductions, resource status and blackout times, resource types and resource groups, images, CSV import/export, delegated group administration (HiWis get a role with "manage groups").

## Capabilities

### New Capabilities
- `resources`: Resource data, materials, booking access, group schedules, end-of-booking rule, booking rule check, deletion.
- `user-groups`: Groups and their members.
- `resource-management-ui`: Pages to manage resources and groups, navigation entries, localization.

### Modified Capabilities
- `opening-hours`: Requirement "Delete only unused schedules" also rejects deletion while a resource uses the schedule (default or group schedule). The capability exists only in the unarchived change `add-opening-hours-management`; that change must be archived before this one.

## Impact

- New domain folder `Slotter/Resources` (rules without EF/UI), group entities, EF Core migration.
- `Slotter/Authorization/Permissions.cs`: two permissions; resx keys.
- Blazor pages in `Slotter/Components/Pages/Resources` and `.../Groups`, `AdminNavGroup.razor` entries, resx strings (en, de).
- `OpeningHoursService` delete check.
- Tests in `Slotter.Tests`; `docs/decisions.md` entry (groups without roles, booking access model).
