# Proposal

## Why

Slotter has opening hours and roles but nothing to book. Resources (machines, rooms, introductions) and the rules who may book them are the base for every booking use case. In the legacy system (Booked Scheduler) booking rights come from user groups ("machine permission = member of the device group"), opening hours are fixed per resource, and material prices live outside the system in the wiki.

## What Changes

- **Resources** can be created, edited and deleted: name (unique), description, price per hour, number of parallel bookings (instances), slot length, minimum booking duration, opening hours schedule.
- **Roles for booking**: the roles from role management serve both management permissions and booking. No separate user groups.
- **Booking access** per resource: bookable by all signed-in users, or only by holders of selected roles. `Administrator` always has access.
- **Self-booking** per resource, separate from booking access: nobody (default; staff book for users, e.g. while payment is collected in advance), everyone with access, or selected roles. `Administrator` always may.
- **Booking for others** as a permission "book for others" in the permission catalog, assigned to roles once (not per resource): holders may book any resource for another user who has booking access. `Administrator` holds it implicitly.
- **Opening hours per role**: a resource has a default schedule and optional other schedules for selected roles (e.g. OIL team may book during building hours).
- **End of a booking** relative to opening hours, per resource: within opening hours (default), end may exceed opening hours (3D printer), or end must fall into a later opening window (loan over the weekend).
- **Materials** per resource: name, price per hour, and whether the price adds to or replaces the resource price. Optional flag "material required"; otherwise "no material" is allowed.
- **Rule check** for later booking use cases: given the booking user, the user the booking is for and an interval, the system decides whether the booking is allowed and fits slot length, minimum duration and opening hours.
- **Permission** "manage resources" in the permission catalog; page in the administration navigation, visible per permission.
- **Deleting a schedule or a role** is rejected while a resource uses it.
- Out of scope: bookings and their deletion with the resource (no bookings exist yet), booking attributes such as cost bearer, materials unlocked by introductions, resource status and blackout times, resource types and resource groups, images, CSV import/export, a separate permission to only manage role members.

## Capabilities

### New Capabilities
- `resources`: Resource data, materials, booking access, booking for others, role schedules, end-of-booking rule, booking rule check, deletion.
- `resource-management-ui`: Pages to manage resources, navigation entry, localization.

### Modified Capabilities
- `opening-hours`: "Delete only unused schedules" also rejects deletion while a resource uses the schedule. Exists only in the unarchived change `add-opening-hours-management`.
- `access-control`: "Delete a role" is rejected while a resource uses the role. Exists only in the unarchived change `add-role-management`.
- `role-management-ui`: "Delete a role from the UI" shows the resources that use the role. Exists only in the unarchived change `add-role-management`.

Both earlier changes must be archived before this one.

## Impact

- New domain folder `Slotter/Resources` (rules without EF/UI), EF Core migration; resource tables reference `AspNetRoles`.
- `Slotter/Authorization/Permissions.cs`: permissions `ManageResources` and `BookForOthers`; resx keys. `RoleService.DeleteAsync` usage check.
- Blazor pages in `Slotter/Components/Pages/Resources`, `AdminNavGroup.razor` entry, resx strings (en, de).
- `OpeningHoursService` delete check.
- Tests in `Slotter.Tests`; `docs/decisions.md` entry (roles for booking access).
